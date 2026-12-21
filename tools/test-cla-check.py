"""Regression test for tools/cla-check.py (the logic without the GitHub API).

Usage: python tools/test-cla-check.py   (exit code 0 = ok)

Covers: the sign phrase and `recheck` (exact, surrounding blanks allowed); authors of commits with and without a GitHub
account, each login once; unsigned authors (case-insensitive login, user id of a renamed account, allow list);
adding a signature (format of cla.json, no duplicate); the bot comment for open and for complete signatures.
"""
import importlib.util
import json
import os

TOOLS = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('cla_check', os.path.join(TOOLS, 'cla-check.py'))
cla = importlib.util.module_from_spec(spec)
spec.loader.exec_module(cla)

FAILED = []


def expect(cond, msg):
    if not cond:
        FAILED.append(msg)
    print(('ok   ' if cond else 'FAIL ') + msg)


def commit(login=None, uid=None, name='Someone'):
    return {'author': {'login': login, 'id': uid} if login else None, 'commit': {'author': {'name': name}}}


expect(cla.is_sign_comment('I have read the CLA Document and I hereby sign the CLA'), 'sign phrase')
expect(cla.is_sign_comment('  I have read the CLA Document and I hereby sign the CLA\n'), 'sign phrase with blanks')
expect(not cla.is_sign_comment('I have read the CLA Document and I hereby sign the CLA, thanks'), 'sign phrase plus text')
expect(cla.is_recheck_comment('recheck') and cla.is_recheck_comment('Recheck\n'), 'recheck')
expect(not cla.is_recheck_comment('please recheck'), 'recheck inside a sentence')

authors, unlinked = cla.committers([commit('Alice', 1), commit('alice', 1), commit('bob', 2),
                                    commit(name='Carol'), commit(name='Carol')])
expect(list(authors) == ['alice', 'bob'] and authors['alice']['login'] == 'Alice', 'authors once, first spelling')
expect(unlinked == ['Carol'], 'commit without account, once')

signatures = {'signedContributors': [{'name': 'ALICE', 'id': 1}, {'name': 'old-bob', 'id': 2}]}
expect(cla.unsigned(authors, signatures, []) == [], 'signed by login (case) and by id (renamed)')
authors2, _ = cla.committers([commit('dave', 4), commit('sebllll', 5), commit('dependabot[bot]', 6)])
missing = cla.unsigned(authors2, signatures, ['SEBLLLL', 'dependabot[bot]'])
expect([a['login'] for a in missing] == ['dave'], 'allow list, unsigned author')

comment = {'id': 99, 'created_at': '2026-12-03T10:00:00Z'}
added = cla.add_signature(signatures, {'login': 'dave', 'id': 4}, comment, 7, 12)
expect(added['signedContributors'][-1] == {'name': 'dave', 'id': 4, 'comment_id': 99,
                                           'created_at': '2026-12-03T10:00:00Z', 'repoId': 7, 'pullRequestNo': 12},
       'signature entry in the format of cla.json')
expect(len(signatures['signedContributors']) == 2, 'input not changed')
expect(cla.add_signature(added, {'login': 'Dave', 'id': 4}, comment, 7, 13) is None, 'no second signature')
expect(json.loads(cla.encode_signatures(added).decode('utf-8')) == added, 'encoding round trip')

text = cla.comment_text(missing, ['Carol'], 'https://example.org/CLA.md')
expect(text.startswith(cla.MARKER) and cla.SIGN_PHRASE in text and '@dave' in text and '`Carol`' in text,
       'comment for open signatures')
done = cla.comment_text([], [], 'https://example.org/CLA.md')
expect(done.startswith(cla.MARKER) and 'All authors' in done, 'comment when all signed')

if FAILED:
    print(f'\n{len(FAILED)} failed')
    raise SystemExit(1)
print('\nall ok')
