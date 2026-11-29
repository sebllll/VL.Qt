using System;
using System.Collections.Immutable;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using Rectangle = VL.Qt.Elements.Rectangle;

namespace VL.Qt.Tests.Reconciliation
{
    // Uniform arrays: LIST entries of SET_UNIFORMS and of a SHADER link, their change detection and the Spread nodes.
    [TestFixture]
    public class UniformArrayWriterTests
    {
        private static readonly ItemMirror[] s_noChildren = Array.Empty<ItemMirror>();

        private static string Unifs(RecordingSink sink) => sink.Commands.Single(c => c.StartsWith("UNIFORMS", StringComparison.Ordinal));

        private static Shader ShaderOf(params Uniform[] uniforms) => new() { Uniforms = uniforms.ToSpread() };

        private static string Write(params Uniform[] uniforms)
        {
            var sink = new RecordingSink();
            UniformWriter.Write(sink, 5, new ShaderMirror(), ShaderOf(uniforms), s_noChildren);
            return Unifs(sink);
        }

        [Test]
        public void EveryElementType_IsWrittenAsFlatList()
        {
            var cmd = Write(
                Uniform.Array("f", new[] { 1f, 2f }.ToSpread()),
                Uniform.Array("i", new[] { 3, 4 }.ToSpread()),
                Uniform.Array("b", new[] { true, false }.ToSpread()),
                Uniform.Array("v2", new[] { new Vector2(1, 2), new Vector2(3, 4) }.ToSpread()),
                Uniform.Array("v3", new[] { new Vector3(1, 2, 3) }.ToSpread()),
                Uniform.Array("v4", new[] { new Vector4(1, 2, 3, 4) }.ToSpread()),
                Uniform.Array("c", new[] { new Color4(0.5f, 0.25f, 0.125f, 0.75f) }.ToSpread()),
                Uniform.Array("m", new[] { Matrix.Identity }.ToSpread()));
            Assert.That(cmd, Does.Contain($" f=list<{Protocol.ValueType.F32}>(1,2)"));
            Assert.That(cmd, Does.Contain($" i=list<{Protocol.ValueType.I32}>(3,4)"));
            Assert.That(cmd, Does.Contain($" b=list<{Protocol.ValueType.Bool}>(1,0)"));
            Assert.That(cmd, Does.Contain($" v2=list<{Protocol.ValueType.Vec2}>(1,2,3,4)"));
            Assert.That(cmd, Does.Contain($" v3=list<{Protocol.ValueType.Vec3}>(1,2,3)"));
            Assert.That(cmd, Does.Contain($" v4=list<{Protocol.ValueType.Vec4}>(1,2,3,4)"));
            Assert.That(cmd, Does.Contain($" c=list<{Protocol.ValueType.Color}>(0.5,0.25,0.125,0.75)"), "straight alpha");
            Assert.That(cmd, Does.Contain($" m=list<{Protocol.ValueType.Mat4}>(1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1)"));
        }

        [Test]
        public void EmptyAndMissingSpread_AreEmptyLists()
        {
            var cmd = Write(Uniform.Array("a", Spread<float>.Empty), Uniform.Array("b", (Spread<int>?)null));
            Assert.That(cmd, Does.Contain($" a=list<{Protocol.ValueType.F32}>()"));
            Assert.That(cmd, Does.Contain($" b=list<{Protocol.ValueType.I32}>()"));
        }

        [Test]
        public void MoreThanTheMaximum_IsCutInsteadOfThrowing()
        {
            var cmd = Write(Uniform.Array("a", new float[Protocol.ListValueMaxCount + 10].ToSpread()));
            var start = cmd.IndexOf('(', cmd.IndexOf("a=list", StringComparison.Ordinal)) + 1;
            Assert.That(cmd[start..^1].Split(',').Length, Is.EqualTo(Protocol.ListValueMaxCount));
        }

        [Test]
        public void Diff_SameContentSendsNothing_ChangedElementSendsOnlyThatArray()
        {
            var sink = new RecordingSink();
            var mirror = new ShaderMirror();
            Shader Effect(float w0, int i0) => ShaderOf(Uniform.Array("w", new[] { w0, 2f }.ToSpread()), Uniform.Array("k", new[] { i0 }.ToSpread()), Uniform.Float("x", 1));
            UniformWriter.Write(sink, 5, mirror, Effect(1, 7), s_noChildren);
            Assert.That(sink.Count, Is.EqualTo(1));

            sink.Clear();
            UniformWriter.Write(sink, 5, mirror, Effect(1, 7), s_noChildren);
            Assert.That(sink.Count, Is.EqualTo(0), "new spread instances with equal elements: nothing sent");

            UniformWriter.Write(sink, 5, mirror, Effect(1.5f, 7), s_noChildren);
            var diff = Unifs(sink);
            Assert.That(diff, Does.Contain(" w=list"));
            Assert.That(diff, Does.Not.Contain(" k=").And.Not.Contain(" x="));

            sink.Clear();
            UniformWriter.Write(sink, 5, mirror, ShaderOf(Uniform.Array("w", new[] { 1.5f }.ToSpread()), Uniform.Array("k", new[] { 7 }.ToSpread()), Uniform.Float("x", 1)), s_noChildren);
            Assert.That(Unifs(sink), Does.Contain(" w=list").And.Not.Contain(" k="), "a shorter array is a change");
        }

        [Test]
        public void Diff_RemovedArray_ClearsTable()
        {
            var sink = new RecordingSink();
            var mirror = new ShaderMirror();
            UniformWriter.Write(sink, 5, mirror, ShaderOf(Uniform.Array("w", new[] { 1f }.ToSpread())), s_noChildren);
            sink.Clear();
            UniformWriter.Write(sink, 5, mirror, new Shader(), s_noChildren);
            Assert.That(Unifs(sink), Does.StartWith("UNIFORMS 5 1"));
        }

        [Test]
        public void Diff_NaNIsNotSentAgain()
        {
            var sink = new RecordingSink();
            var mirror = new ShaderMirror();
            Shader Effect() => ShaderOf(Uniform.Array("w", new[] { float.NaN }.ToSpread()));
            UniformWriter.Write(sink, 5, mirror, Effect(), s_noChildren);
            sink.Clear();
            UniformWriter.Write(sink, 5, mirror, Effect(), s_noChildren);
            Assert.That(sink.Count, Is.EqualTo(0));
        }

        [Test]
        public void Visit_UnchangedArray_DoesNotAllocate()
        {
            var sink = new CountingSink();
            var mirror = new ShaderMirror();
            var a = ShaderOf(Uniform.Array("w", new float[64].ToSpread()), Uniform.Array("m", new Matrix[4].ToSpread()));
            var b = ShaderOf(Uniform.Array("w", new float[64].ToSpread()), Uniform.Array("m", new Matrix[4].ToSpread()));
            UniformWriter.Write(sink, 5, mirror, a, s_noChildren);
            UniformWriter.Write(sink, 5, mirror, b, s_noChildren);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                UniformWriter.Write(sink, 5, mirror, i % 2 == 0 ? a : b, s_noChildren);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(1024));
            Assert.That(sink.Lists, Is.EqualTo(2), "only the first visit sent the two arrays");
        }

        private sealed class CountingSink : NullCommandSink
        {
            public int Lists;

            public override void UniformListF32(ReadOnlySpan<char> name, ushort elementType, ReadOnlySpan<float> values) => Lists++;
        }

        [Test]
        public void ShaderLink_WritesArrays()
        {
            var sink = new RecordingSink();
            var rec = new Reconciler(sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
            var effect = new ShaderEffect(null, Protocol.EffectTemplate.Single, ImmutableArray.Create(7UL),
                new[] { Uniform.Array("w", new[] { 0.5f, 1f }.ToSpread()), Uniform.Array("p", new[] { new Vector2(1, 2) }.ToSpread()) }.ToSpread(), new RectangleF(0, 0, 0, 0), 1);
            rec.Update(new Rectangle { Effect = effect }, SpaceMapping.Default);
            var chain = sink.OfOp("CHAIN").Single();
            Assert.That(chain, Does.Contain($" w=list<{Protocol.ValueType.F32}>(0.5,1)"));
            Assert.That(chain, Does.Contain($" p=list<{Protocol.ValueType.Vec2}>(1,2)"));
        }

        [Test]
        public void SpreadNodes_BuildArrayUniforms()
        {
            var floats = new[] { 1f }.ToSpread();
            var u = UniformSpreadNodes.Float("w", floats);
            Assert.That(u.Name, Is.EqualTo("w"));
            Assert.That(u.ValueType, Is.EqualTo(Protocol.ValueType.List));
            Assert.That(u.ElementType, Is.EqualTo(Protocol.ValueType.F32));
            Assert.That(u.Items, Is.SameAs(floats));
            Assert.That(UniformSpreadNodes.Int("a", null).ElementType, Is.EqualTo(Protocol.ValueType.I32));
            Assert.That(UniformSpreadNodes.Bool("a", null).ElementType, Is.EqualTo(Protocol.ValueType.Bool));
            Assert.That(UniformSpreadNodes.Vector2("a", null).ElementType, Is.EqualTo(Protocol.ValueType.Vec2));
            Assert.That(UniformSpreadNodes.Vector3("a", null).ElementType, Is.EqualTo(Protocol.ValueType.Vec3));
            Assert.That(UniformSpreadNodes.Vector4("a", null).ElementType, Is.EqualTo(Protocol.ValueType.Vec4));
            Assert.That(UniformSpreadNodes.Color("a", null).ElementType, Is.EqualTo(Protocol.ValueType.Color));
            Assert.That(UniformSpreadNodes.Matrix("a", null).ElementType, Is.EqualTo(Protocol.ValueType.Mat4));
            Assert.That(UniformSpreadNodes.Matrix("a", null).Items!.Count, Is.EqualTo(0), "nothing is the empty spread");
        }
    }
}
