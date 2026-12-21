#!/usr/bin/env python3
"""CLA check of a pull request, run by .github/workflows/cla.yml (no third-party action).

The signatures are signatures/cla.json on the branch cla-signatures, in the format of the former
contributor-assistant action, which tools/update-contributors.py reads as well:
  {"signedContributors": [{"name": "<login>", "id": <user id>, "comment_id": ..., "created_at": "...",
                           "repoId": ..., "pullRequestNo": ...}, ...]}

What it does, by event (read from GITHUB_EVENT_NAME and GITHUB_EVENT_PATH):
  pull_request_target  Lists the authors of the commits of the pull request. A login that is neither on the allow list
                       nor in cla.json, or a commit without a GitHub account, fails the check (exit code 1); the bot
                       comment of the pull request says who has to sign and how. When all signed, an existing bot
                       comment says so. The job is the status check "CLA Assistant".
  issue_comment        On a pull request, the comment SIGN_PHRASE by an author who has not signed yet adds the
                       signature to cla.json (contents API, retried on a conflict); SIGN_PHRASE and RECHECK then re-run
                       the last pull_request_target run of this workflow for the head commit (once it finished), which
                       updates the status.
                       The issue_comment run itself always succeeds: its check belongs to the default branch.

It reads the pull request through the API and never checks out or runs its code.

Usage (in the workflow; GITHUB_TOKEN, GITHUB_REPOSITORY, GITHUB_EVENT_NAME, GITHUB_EVENT_PATH from the environment):
  python3 tools/cla-check.py --document <url of CLA.md> [--allow <login> ...]
                             [--branch cla-signatures] [--signatures signatures/cla.json] [--workflow cla.yml]

Logins are compared case-insensitively; a signature also counts when only its user id matches (renamed account).
"""

import argparse
import base64
import json
import os
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

SIGN_PHRASE = "I have read the CLA Document and I hereby sign the CLA"
RECHECK = "recheck"
# Marks the one comment of this check in a pull request, so later runs edit it instead of adding comments.
MARKER = "<!-- cla-check -->"
API = "https://api.github.com"


def is_sign_comment(body):
    return body.strip() == SIGN_PHRASE


def is_recheck_comment(body):
    return body.strip().lower() == RECHECK


def signed_keys(data):
    """Returns the lower-case logins and the user ids of all signatures."""
    names, ids = set(), set()
    for entry in data.get("signedContributors", []):
        if entry.get("name"):
            names.add(entry["name"].lower())
        if entry.get("id") is not None:
            ids.add(entry["id"])
    return names, ids


def committers(commits):
    """Returns (authors, unlinked) of a list of pull request commits from the REST API.

    authors maps the lower-case login to {"login", "id"}; unlinked lists the git author names of commits that have no
    GitHub account (an e-mail address GitHub does not know).
    """
    authors, unlinked = {}, []
    for commit in commits:
        user = commit.get("author")
        if user and user.get("login"):
            authors.setdefault(user["login"].lower(), {"login": user["login"], "id": user.get("id")})
        else:
            name = ((commit.get("commit") or {}).get("author") or {}).get("name") or "unknown"
            if name not in unlinked:
                unlinked.append(name)
    return authors, unlinked


def unsigned(authors, signatures, allow):
    """Returns the authors (in order of the commits) who are neither allowed nor signed."""
    names, ids = signed_keys(signatures)
    allow_keys = {login.lower() for login in allow}
    return [a for key, a in authors.items()
            if key not in allow_keys and key not in names and a["id"] not in ids]


def add_signature(signatures, user, comment, repo_id, pr_number):
    """Returns cla.json with the signature of user appended, or None if user has already signed."""
    names, ids = signed_keys(signatures)
    if user["login"].lower() in names or user["id"] in ids:
        return None
    entries = list(signatures.get("signedContributors", []))
    entries.append({
        "name": user["login"],
        "id": user["id"],
        "comment_id": comment["id"],
        "created_at": comment["created_at"],
        "repoId": repo_id,
        "pullRequestNo": pr_number,
    })
    return {**signatures, "signedContributors": entries}


def comment_text(missing, unlinked, document):
    """Returns the bot comment for the open signatures, or the all-signed text when nothing is open."""
    if not missing and not unlinked:
        return f"{MARKER}\nAll authors of this pull request have signed the [CLA]({document}). Thank you!\n"
    lines = [
        MARKER,
        f"Thank you for your contribution! Before it can be merged, every author of its commits signs the "
        f"[Contributor License Agreement]({document}) once, by writing this comment in the pull request:",
        "",
        "```",
        SIGN_PHRASE,
        "```",
        "",
    ]
    if missing:
        lines.append("Not signed yet: " + ", ".join(f"@{a['login']}" for a in missing) + ".")
    if unlinked:
        lines.append("Commits whose author has no GitHub account (the e-mail address of the commit is not linked to "
                     "one): " + ", ".join(f"`{name}`" for name in unlinked) + ". Add the address to your GitHub "
                     "account or change the author of the commits, then comment `recheck`.")
    lines.append("")
    lines.append("Comment `recheck` to run the check again.")
    return "\n".join(lines) + "\n"


def encode_signatures(data):
    return (json.dumps(data, indent=2) + "\n").encode("utf-8")


class GitHub:
    def __init__(self, token, repo):
        self._token = token
        self.repo = repo

    def request(self, method, path, body=None):
        url = path if path.startswith("https://") else f"{API}/repos/{self.repo}{path}"
        data = json.dumps(body).encode("utf-8") if body is not None else None
        req = urllib.request.Request(url, data=data, method=method, headers={
            "Authorization": f"Bearer {self._token}",
            "Accept": "application/vnd.github+json",
            "X-GitHub-Api-Version": "2022-11-28",
            "User-Agent": "cla-check",
        })
        with urllib.request.urlopen(req) as resp:
            text = resp.read().decode("utf-8")
            return json.loads(text) if text else None

    def paged(self, path):
        sep = "&" if "?" in path else "?"
        page, items = 1, []
        while True:
            chunk = self.request("GET", f"{path}{sep}per_page=100&page={page}")
            items.extend(chunk)
            if len(chunk) < 100:
                return items
            page += 1

    def read_signatures(self, branch, path):
        """Returns (data, sha) of the signature file; (empty, None) if it does not exist yet."""
        try:
            got = self.request("GET", f"/contents/{urllib.parse.quote(path)}?ref={urllib.parse.quote(branch)}")
        except urllib.error.HTTPError as e:
            if e.code == 404:
                return {"signedContributors": []}, None
            raise
        return json.loads(base64.b64decode(got["content"]).decode("utf-8-sig")), got["sha"]

    def write_signatures(self, branch, path, data, sha, message):
        body = {
            "message": message,
            "content": base64.b64encode(encode_signatures(data)).decode("ascii"),
            "branch": branch,
        }
        if sha:
            body["sha"] = sha
        self.request("PUT", f"/contents/{urllib.parse.quote(path)}", body)


def upsert_comment(gh, pr_number, text, create):
    """Edits the bot comment of the pull request; creates it only if create is true."""
    for comment in gh.paged(f"/issues/{pr_number}/comments"):
        if MARKER in (comment.get("body") or "") and (comment.get("user") or {}).get("type") == "Bot":
            if comment["body"] != text:
                gh.request("PATCH", f"/issues/comments/{comment['id']}", {"body": text})
            return
    if create:
        gh.request("POST", f"/issues/{pr_number}/comments", {"body": text})


def check(gh, pr_number, args):
    """Checks the pull request, updates its comment and returns True if everyone has signed."""
    signatures, _ = gh.read_signatures(args.branch, args.signatures)
    authors, unlinked = committers(gh.paged(f"/pulls/{pr_number}/commits"))
    missing = unsigned(authors, signatures, args.allow)
    ok = not missing and not unlinked
    upsert_comment(gh, pr_number, comment_text(missing, unlinked, args.document), create=not ok)
    for a in missing:
        print(f"::error::@{a['login']} has not signed the CLA")
    for name in unlinked:
        print(f"::error::A commit by '{name}' has no GitHub account")
    print("All authors have signed the CLA." if ok else "CLA check failed.")
    return ok


def sign(gh, user, comment, repo_id, pr_number, args):
    """Adds the signature of user; retries when another run wrote the file in between."""
    for attempt in range(5):
        signatures, sha = gh.read_signatures(args.branch, args.signatures)
        updated = add_signature(signatures, user, comment, repo_id, pr_number)
        if updated is None:
            print(f"@{user['login']} has already signed.")
            return
        try:
            gh.write_signatures(args.branch, args.signatures, updated, sha,
                                f"@{user['login']} has signed the CLA in #{pr_number}")
            print(f"Signature of @{user['login']} added.")
            return
        except urllib.error.HTTPError as e:
            if e.code not in (409, 422) or attempt == 4:
                raise
            time.sleep(2 * (attempt + 1))


def rerun_check(gh, head_sha, workflow):
    """Re-runs the last pull_request_target run of the workflow for the head commit.

    A run that has not finished may have read the signatures before this one wrote them, so it is awaited first.
    """
    for _ in range(24):
        runs = gh.request("GET", f"/actions/workflows/{workflow}/runs?event=pull_request_target"
                                 f"&head_sha={head_sha}&per_page=1")["workflow_runs"]
        if not runs:
            print("::warning::No pull_request_target run for the head commit; push a commit to start the check.")
            return
        run = runs[0]
        if run["status"] == "completed":
            break
        time.sleep(5)
    else:
        print(f"::warning::Run {run['id']} did not finish; comment `recheck` later.")
        return
    gh.request("POST", f"/actions/runs/{run['id']}/rerun")
    print(f"Run {run['id']} started again.")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--document", required=True)
    parser.add_argument("--allow", action="append", default=[])
    parser.add_argument("--branch", default="cla-signatures")
    parser.add_argument("--signatures", default="signatures/cla.json")
    parser.add_argument("--workflow", default="cla.yml")
    args = parser.parse_args()

    gh = GitHub(os.environ["GITHUB_TOKEN"], os.environ["GITHUB_REPOSITORY"])
    event_name = os.environ["GITHUB_EVENT_NAME"]
    with open(os.environ["GITHUB_EVENT_PATH"], encoding="utf-8") as f:
        event = json.load(f)

    if event_name == "pull_request_target":
        return 0 if check(gh, event["pull_request"]["number"], args) else 1

    if event_name == "issue_comment":
        issue, comment = event["issue"], event["comment"]
        body = comment.get("body") or ""
        if "pull_request" not in issue or not (is_sign_comment(body) or is_recheck_comment(body)):
            return 0
        pr_number = issue["number"]
        if is_sign_comment(body):
            authors, _ = committers(gh.paged(f"/pulls/{pr_number}/commits"))
            login = comment["user"]["login"]
            if login.lower() in authors:
                sign(gh, {"login": login, "id": comment["user"]["id"]}, comment, event["repository"]["id"],
                     pr_number, args)
            else:
                print(f"@{login} is not an author of this pull request; nothing signed.")
        pr = gh.request("GET", f"/pulls/{pr_number}")
        rerun_check(gh, pr["head"]["sha"], args.workflow)
        return 0

    print(f"::warning::Event {event_name} is not handled.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
