using System;
using System.Collections.Generic;
using System.ComponentModel;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Collections;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Turns a tree into the outline of a TreeView: Items in depth-first order (a node, then its children) and the Depth of each. The
    /// outline is built anew only when the tree changed: each frame walks the tree and compares every node and its children with the
    /// last outline, which allocates nothing.
    /// </summary>
    /// <remarks>Takes an IReadOnlyTree of VL.CoreLib (nodes with Children); docs/design/item-views.md, Model.</remarks>
    [ProcessNode(Name = "FlattenTree", Category = Categories.WidgetViews, Tags = "tree, outline, depth, flatten, hierarchy")]
    [Smell(SymbolSmell.Experimental)]
    public sealed class FlattenTreeNode<T> where T : Trees.IReadOnlyTree<T>
    {
        // The last outline, one entry per node: the node, its depth, its Children list and their count.
        private readonly List<(T Node, int Depth, IReadOnlyList<T>? Children, int Count)> _flat = new();
        private readonly EqualityComparer<T> _equality = EqualityComparer<T>.Default;
        private bool _includeRoot;
        private bool _hasRoot;
        private Spread<T> _items = Spread<T>.Empty;
        private Spread<int> _depth = Spread<int>.Empty;

        public FlattenTreeNode(NodeContext nodeContext) { }

        internal FlattenTreeNode() { }

        /// <param name="tree">The root of the tree.</param>
        /// <param name="includeRoot">True: the root is the first row (depth 0). False: its children are the top level.</param>
        /// <param name="items">The nodes of the tree in depth-first order.</param>
        /// <param name="depth">The level of each node, 0 = top level.</param>
        public void Update(
            T tree,
            [DefaultValue(true)] bool includeRoot,
            out Spread<T> items,
            out Spread<int> depth)
        {
            bool hasRoot = tree is not null;
            if (hasRoot != _hasRoot || includeRoot != _includeRoot || (hasRoot && !Same(tree!, includeRoot)))
            {
                _hasRoot = hasRoot;
                _includeRoot = includeRoot;
                Build(tree, includeRoot);
            }
            items = _items;
            depth = _depth;
        }

        // Returns true if the tree has the shape of the last outline: same nodes, depths, Children lists and counts in the same order.
        private bool Same(T root, bool includeRoot)
        {
            int position = 0;
            bool same = includeRoot ? Walk(root, 0, ref position) : WalkChildren(root, 0, ref position);
            return same && position == _flat.Count;
        }

        private bool Walk(T node, int depth, ref int position)
        {
            if (position >= _flat.Count)
                return false;
            var children = node.Children;
            var (n, d, c, count) = _flat[position++];
            if (d != depth || !_equality.Equals(n, node) || !ReferenceEquals(c, children) || count != (children?.Count ?? 0))
                return false;
            return WalkChildren(node, depth + 1, ref position, children);
        }

        private bool WalkChildren(T root, int depth, ref int position) => WalkChildren(root, depth, ref position, root.Children);

        private bool WalkChildren(T node, int depth, ref int position, IReadOnlyList<T>? children)
        {
            if (children is null)
                return true;
            for (int i = 0; i < children.Count; i++)
                if (!Walk(children[i], depth, ref position))
                    return false;
            return true;
        }

        private void Build(T? root, bool includeRoot)
        {
            _flat.Clear();
            if (root is not null)
            {
                if (includeRoot)
                    Add(root, 0);
                else if (root.Children is { } top)
                    for (int i = 0; i < top.Count; i++)
                        Add(top[i], 0);
            }
            var items = new SpreadBuilder<T>(_flat.Count);
            var depth = new SpreadBuilder<int>(_flat.Count);
            foreach (var (node, d, _, _) in _flat)
            {
                items.Add(node);
                depth.Add(d);
            }
            _items = items.ToSpread();
            _depth = depth.ToSpread();
        }

        private void Add(T node, int depth)
        {
            var children = node.Children;
            _flat.Add((node, depth, children, children?.Count ?? 0));
            if (children is null)
                return;
            for (int i = 0; i < children.Count; i++)
                Add(children[i], depth + 1);
        }
    }
}
