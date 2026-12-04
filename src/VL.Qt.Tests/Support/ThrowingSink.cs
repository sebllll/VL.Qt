using System;
using Stride.Core.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Support
{
    /// <summary>
    /// Fault injection for reconciler tests: forwards every command to a <see cref="RecordingSink"/> and throws an
    /// <see cref="InjectedFault"/> when the <see cref="ThrowAt"/>-th command arrives (that command is not recorded, the
    /// next ones are again). A command is a Create, Destroy, Reparent, Bind, Set* or the Begin* of a multi-entry command;
    /// the entries in between do not count. <see cref="ThrowAt"/> 0 means never.
    /// </summary>
    internal sealed class ThrowingSink : ICommandSink
    {
        /// <summary>The exception the sink throws.</summary>
        internal sealed class InjectedFault : Exception
        {
            public InjectedFault(int command) : base($"injected fault at command {command}") { }
        }

        private readonly RecordingSink _inner = new();

        /// <summary>What reached the inner sink.</summary>
        public RecordingSink Recorded => _inner;

        /// <summary>1-based number of the command that throws; 0 = never. Counting starts at <see cref="Count"/> 0.</summary>
        public int ThrowAt { get; set; }

        /// <summary>Commands seen so far, the throwing one included.</summary>
        public int Count { get; private set; }

        /// <summary>Counts the command-count from 0 again and forgets what was recorded; <see cref="ThrowAt"/> stays.</summary>
        public void Restart()
        {
            Count = 0;
            _inner.Clear();
        }

        private void Tick()
        {
            if (++Count == ThrowAt)
                throw new InjectedFault(Count);
        }

        public void Create(uint id, ushort type) { Tick(); _inner.Create(id, type); }
        public void Destroy(uint id) { Tick(); _inner.Destroy(id); }
        public void Reparent(uint id, uint parent, uint index) { Tick(); _inner.Reparent(id, parent, index); }
        public void Bind(uint id, uint feedbackId) { Tick(); _inner.Bind(id, feedbackId); }

        public void SetF32(uint id, ushort prop, float value) { Tick(); _inner.SetF32(id, prop, value); }
        public void SetI32(uint id, ushort prop, int value) { Tick(); _inner.SetI32(id, prop, value); }
        public void SetBool(uint id, ushort prop, bool value) { Tick(); _inner.SetBool(id, prop, value); }
        public void SetColor(uint id, ushort prop, float r, float g, float b, float a) { Tick(); _inner.SetColor(id, prop, r, g, b, a); }
        public void SetRect(uint id, ushort prop, float x, float y, float width, float height) { Tick(); _inner.SetRect(id, prop, x, y, width, height); }
        public void SetMat4(uint id, ushort prop, in Matrix m) { Tick(); _inner.SetMat4(id, prop, m); }
        public void SetString(uint id, ushort prop, ReadOnlySpan<char> value) { Tick(); _inner.SetString(id, prop, value); }
        public void SetF32Array(uint id, ushort prop, ReadOnlySpan<float> values) { Tick(); _inner.SetF32Array(id, prop, values); }
        public void SetPath(uint id, ushort prop, ReadOnlySpan<byte> verbs, ReadOnlySpan<float> points) { Tick(); _inner.SetPath(id, prop, verbs, points); }
        public void SetRef(uint id, ushort prop, uint refId) { Tick(); _inner.SetRef(id, prop, refId); }
        public void SetU64(uint id, ushort prop, ulong value) { Tick(); _inner.SetU64(id, prop, value); }
        public void SetStringList(uint id, ushort prop, ReadOnlySpan<string> values) { Tick(); _inner.SetStringList(id, prop, values); }
        public void SetI32List(uint id, ushort prop, ReadOnlySpan<int> values) { Tick(); _inner.SetI32List(id, prop, values); }
        public void SetVec2(uint id, ushort prop, float x, float y) { Tick(); _inner.SetVec2(id, prop, x, y); }
        public void SetIvec2(uint id, ushort prop, int x, int y) { Tick(); _inner.SetIvec2(id, prop, x, y); }

        public void BeginStyle(uint id, ushort flags) { Tick(); _inner.BeginStyle(id, flags); }
        public void StyleColor(ushort field, byte state, float r, float g, float b, float a) => _inner.StyleColor(field, state, r, g, b, a);
        public void StyleF32(ushort field, byte state, float value) => _inner.StyleF32(field, state, value);
        public void EndStyle() => _inner.EndStyle();
        public void BeginTextStyles(uint id, ushort flags) { Tick(); _inner.BeginTextStyles(id, flags); }
        public void TextStyleUnset(ushort slot, ushort field) => _inner.TextStyleUnset(slot, field);
        public void TextStyleF32(ushort slot, ushort field, float value) => _inner.TextStyleF32(slot, field, value);
        public void TextStyleI32(ushort slot, ushort field, int value) => _inner.TextStyleI32(slot, field, value);
        public void TextStyleBool(ushort slot, ushort field, bool value) => _inner.TextStyleBool(slot, field, value);
        public void TextStyleColor(ushort slot, ushort field, float r, float g, float b, float a) => _inner.TextStyleColor(slot, field, r, g, b, a);
        public void TextStyleString(ushort slot, ushort field, ReadOnlySpan<char> value) => _inner.TextStyleString(slot, field, value);
        public void TextStyleAxes(ushort slot, ushort field, ReadOnlySpan<FontAxis> axes) => _inner.TextStyleAxes(slot, field, axes);
        public void TextStyleFeatures(ushort slot, ushort field, ReadOnlySpan<FontFeature> features) => _inner.TextStyleFeatures(slot, field, features);
        public void EndTextStyles() => _inner.EndTextStyles();
        public void SetRichText(uint id, RichText text) { Tick(); _inner.SetRichText(id, text); }
        public void SetModel(uint id, ReadOnlySpan<ModelEdit> edits, ReadOnlySpan<int> depths) { Tick(); _inner.SetModel(id, edits, depths); }

        public void BeginUniforms(uint id, ushort flags) { Tick(); _inner.BeginUniforms(id, flags); }
        public void UniformF32(ReadOnlySpan<char> name, float value) => _inner.UniformF32(name, value);
        public void UniformI32(ReadOnlySpan<char> name, int value) => _inner.UniformI32(name, value);
        public void UniformBool(ReadOnlySpan<char> name, bool value) => _inner.UniformBool(name, value);
        public void UniformVec2(ReadOnlySpan<char> name, float x, float y) => _inner.UniformVec2(name, x, y);
        public void UniformVec3(ReadOnlySpan<char> name, float x, float y, float z) => _inner.UniformVec3(name, x, y, z);
        public void UniformVec4(ReadOnlySpan<char> name, float x, float y, float z, float w) => _inner.UniformVec4(name, x, y, z, w);
        public void UniformIvec2(ReadOnlySpan<char> name, int x, int y) => _inner.UniformIvec2(name, x, y);
        public void UniformColor(ReadOnlySpan<char> name, float r, float g, float b, float a) => _inner.UniformColor(name, r, g, b, a);
        public void UniformMat4(ReadOnlySpan<char> name, in Matrix m) => _inner.UniformMat4(name, m);
        public void UniformRef(ReadOnlySpan<char> name, uint refId) => _inner.UniformRef(name, refId);
        public void UniformU64(ReadOnlySpan<char> name, ulong value) => _inner.UniformU64(name, value);
        public void UniformSampler(ReadOnlySpan<char> name, ulong packed) => _inner.UniformSampler(name, packed);
        public void UniformListF32(ReadOnlySpan<char> name, ushort elementType, ReadOnlySpan<float> values) => _inner.UniformListF32(name, elementType, values);
        public void UniformListI32(ReadOnlySpan<char> name, ReadOnlySpan<int> values) => _inner.UniformListI32(name, values);
        public void UniformListBool(ReadOnlySpan<char> name, ReadOnlySpan<bool> values) => _inner.UniformListBool(name, values);
        public void EndUniforms() => _inner.EndUniforms();

        public void BeginQmlProperties(uint id, ushort flags) { Tick(); _inner.BeginQmlProperties(id, flags); }
        public void QmlPropertyF32(ReadOnlySpan<char> name, float value) => _inner.QmlPropertyF32(name, value);
        public void QmlPropertyI32(ReadOnlySpan<char> name, int value) => _inner.QmlPropertyI32(name, value);
        public void QmlPropertyBool(ReadOnlySpan<char> name, bool value) => _inner.QmlPropertyBool(name, value);
        public void QmlPropertyColor(ReadOnlySpan<char> name, float r, float g, float b, float a) => _inner.QmlPropertyColor(name, r, g, b, a);
        public void QmlPropertyVec2(ReadOnlySpan<char> name, float x, float y) => _inner.QmlPropertyVec2(name, x, y);
        public void QmlPropertyVec3(ReadOnlySpan<char> name, float x, float y, float z) => _inner.QmlPropertyVec3(name, x, y, z);
        public void QmlPropertyVec4(ReadOnlySpan<char> name, float x, float y, float z, float w) => _inner.QmlPropertyVec4(name, x, y, z, w);
        public void QmlPropertyRect(ReadOnlySpan<char> name, float x, float y, float width, float height) => _inner.QmlPropertyRect(name, x, y, width, height);
        public void QmlPropertyString(ReadOnlySpan<char> name, ReadOnlySpan<char> value) => _inner.QmlPropertyString(name, value);
        public void QmlPropertyListF32(ReadOnlySpan<char> name, ushort elementType, ReadOnlySpan<float> values) => _inner.QmlPropertyListF32(name, elementType, values);
        public void QmlPropertyListI32(ReadOnlySpan<char> name, ReadOnlySpan<int> values) => _inner.QmlPropertyListI32(name, values);
        public void QmlPropertyListBool(ReadOnlySpan<char> name, ReadOnlySpan<bool> values) => _inner.QmlPropertyListBool(name, values);
        public void QmlPropertyListString(ReadOnlySpan<char> name, ReadOnlySpan<string> values) => _inner.QmlPropertyListString(name, values);
        public void QmlPropertyDateTime(ReadOnlySpan<char> name, long milliseconds) => _inner.QmlPropertyDateTime(name, milliseconds);
        public void QmlPropertyFont(ReadOnlySpan<char> name, ReadOnlySpan<char> family, float pixelSize, int weight, bool italic)
            => _inner.QmlPropertyFont(name, family, pixelSize, weight, italic);
        public void QmlPropertyListDateTime(ReadOnlySpan<char> name, ReadOnlySpan<long> values) => _inner.QmlPropertyListDateTime(name, values);
        public void EndQmlProperties() => _inner.EndQmlProperties();

        public void BeginEffectChain(uint id) { Tick(); _inner.BeginEffectChain(id); }
        public void BeginMultiLink() => _inner.BeginMultiLink();
        public void MultiEffectBool(ushort prop, bool value) => _inner.MultiEffectBool(prop, value);
        public void MultiEffectF32(ushort prop, float value) => _inner.MultiEffectF32(prop, value);
        public void MultiEffectI32(ushort prop, int value) => _inner.MultiEffectI32(prop, value);
        public void MultiEffectColor(ushort prop, float r, float g, float b, float a) => _inner.MultiEffectColor(prop, r, g, b, a);
        public void MultiEffectRect(ushort prop, float x, float y, float width, float height) => _inner.MultiEffectRect(prop, x, y, width, height);
        public void MultiEffectRef(ushort prop, uint refId) => _inner.MultiEffectRef(prop, refId);
        public void BeginEffectChainLink(ushort template, ReadOnlySpan<ulong> shaderIds, float paddingLeft, float paddingTop,
            float paddingRight, float paddingBottom, float strength)
            => _inner.BeginEffectChainLink(template, shaderIds, paddingLeft, paddingTop, paddingRight, paddingBottom, strength);
        public void EndLink() => _inner.EndLink();
        public void EndEffectChain() => _inner.EndEffectChain();
    }
}
