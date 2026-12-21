extern alias corelib;
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using VL.Lib.Collections;
using VL.Qt.Nodes;
using Trees = corelib::VL.Lib.Collections.Trees;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>
    /// FlattenTree: a tree of VL.CoreLib into the outline (depth-first items and depths), with or without the root, built anew only when
    /// a node, a Children list or its count changed, and no allocation for an unchanged tree.
    /// </summary>
    public class FlattenTreeNodeTests
    {
        private sealed class Node : Trees.IReadOnlyTree<Node>
        {
            public Node(string name, params Node[] kids)
            {
                Name = name;
                Kids = new List<Node>(kids);
            }

            public string Name { get; }
            public List<Node> Kids { get; }
            IReadOnlyList<Node> Trees.IReadOnlyTree<Node>.Children => Kids;
            IReadOnlyList<Trees.IReadOnlyTreeNode> Trees.IReadOnlyTreeNode.Children => Kids;
            public override string ToString() => Name;
        }

        private static Node Sample() => new("root", new Node("a", new Node("a1"), new Node("a2", new Node("a2x"))), new Node("b"));

        private static (string[] Items, int[] Depth) Flatten(FlattenTreeNode<Node> node, Node tree, bool includeRoot)
        {
            node.Update(tree, includeRoot, out var items, out var depth);
            var names = new string[items.Count];
            for (int i = 0; i < items.Count; i++)
                names[i] = items[i].Name;
            return (names, depth.ToArray());
        }

        [Test]
        public void DepthFirst_WithAndWithoutRoot()
        {
            var tree = Sample();
            Assert.That(Flatten(new FlattenTreeNode<Node>(), tree, true),
                Is.EqualTo((new[] { "root", "a", "a1", "a2", "a2x", "b" }, new[] { 0, 1, 2, 2, 3, 1 })));
            Assert.That(Flatten(new FlattenTreeNode<Node>(), tree, false),
                Is.EqualTo((new[] { "a", "a1", "a2", "a2x", "b" }, new[] { 0, 1, 1, 2, 0 })));
        }

        [Test]
        public void UnchangedTree_SameSpreads_NoAllocation()
        {
            var node = new FlattenTreeNode<Node>();
            var tree = Sample();
            node.Update(tree, true, out var items, out var depth);
            node.Update(tree, true, out _, out _);
            long before = GC.GetAllocatedBytesForCurrentThread();
            node.Update(tree, true, out var items2, out var depth2);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(ReferenceEquals(items, items2) && ReferenceEquals(depth, depth2), "same spreads");
            Assert.That(allocated, Is.EqualTo(0));
        }

        [Test]
        public void ChildAddedToAMutableList_Rebuilds()
        {
            var node = new FlattenTreeNode<Node>();
            var tree = Sample();
            node.Update(tree, false, out var items, out _);
            tree.Kids[1].Kids.Add(new Node("b1"));
            var (names, depth) = Flatten(node, tree, false);
            Assert.That(names, Is.EqualTo(new[] { "a", "a1", "a2", "a2x", "b", "b1" }));
            Assert.That(depth, Is.EqualTo(new[] { 0, 1, 1, 2, 0, 1 }));
        }

        [Test]
        public void ReplacedNode_Rebuilds()
        {
            var node = new FlattenTreeNode<Node>();
            var tree = Sample();
            Flatten(node, tree, true);
            tree.Kids[0].Kids[0] = new Node("c1");
            Assert.That(Flatten(node, tree, true).Items, Is.EqualTo(new[] { "root", "a", "c1", "a2", "a2x", "b" }));
        }
    }
}
