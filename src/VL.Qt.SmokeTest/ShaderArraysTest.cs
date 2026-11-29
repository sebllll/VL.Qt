using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using NUnit.Framework;
using VL.Qt.Interop;
using VL.Qt.Wire;
using VL.Qt;
using static Pixels;

// Uniform arrays (a LIST value in SET_UNIFORMS and in a SHADER link): the shader draws float weights[8] as eight gray bands
// (top half) and vec4 colors[3] as three color bands (bottom half), scaled by a plain float gain.
//   1) full spreads: every band shows its element, a Color element is premultiplied, elements past the array are ignored;
//   2) short spreads: the missing elements are 0 again (the earlier values do not stay);
//   3) wrong kinds: a single value for an array, a spread for a plain member, a wrong element type and an array of arrays are
//      errors at the node;
//   4) the same arrays in a SHADER link of an effect chain.
// Grabs: <outDir>/shader-arrays_*.png.
[TestFixture, NonParallelizable]
public static class ShaderArraysTest
{
    [Test, Category("shader-arrays")]
    public static void ShaderArrays() => Scenario.Run(Run);

    private const string Code =
        "#version 440\n" +
        "layout(location = 0) in vec2 qt_TexCoord0;\n" +
        "layout(location = 0) out vec4 fragColor;\n" +
        "layout(std140, binding = 0) uniform buf { mat4 qt_Matrix; float qt_Opacity; float weights[8]; vec4 colors[3]; float gain; };\n" +
        "void main() {\n" +
        "    vec2 uv = qt_TexCoord0;\n" +
        "    if (uv.y < 0.5) {\n" +
        "        float w = weights[clamp(int(uv.x * 8.0), 0, 7)] * gain;\n" +
        "        fragColor = vec4(w, w, w, 1.0) * qt_Opacity;\n" +
        "    } else {\n" +
        "        fragColor = colors[clamp(int(uv.x * 3.0), 0, 2)] * gain * qt_Opacity;\n" +
        "    }\n" +
        "}\n";

    private const string GridCode =
        "#version 440\n" +
        "layout(location = 0) in vec2 qt_TexCoord0;\n" +
        "layout(location = 0) out vec4 fragColor;\n" +
        "layout(std140, binding = 0) uniform buf { mat4 qt_Matrix; float qt_Opacity; float grid[2][2]; };\n" +
        "void main() { fragColor = vec4(grid[1][1], 0.0, 0.0, 1.0) * qt_Opacity; }\n";

    private const uint Fx = 10, Plain = 20, Grid = 30, Chained = 40;
    private const uint HFx = 1, HPlain = 2, HGrid = 3, HChained = 4;

    private static bool Near(Color c, int r, int g, int b, int tol = 14) => Math.Abs(c.R - r) < tol && Math.Abs(c.G - g) < tol && Math.Abs(c.B - b) < tol;

    // Band centers: the effect sits at (50, 50) and (50, 250), 400 x 100 DIP; weights are the top half (8 bands of 50 DIP), colors the bottom half (3 bands).
    private static Color Weight(Bitmap a, int k, int top = 50) => Px(a, 50 + 50 * k + 25, top + 25);
    private static Color ColorBand(Bitmap a, int k, int top = 50) => Px(a, 50 + 133 * k + 66, top + 75);

    private static ulong Bake(Scenario s, string code, string what)
    {
        Native.vlqt_res_create(Protocol.ResourceKind.Shader, out var id);
        var rc = Native.vlqt_shader_load_source(id, code, Protocol.ShaderStage.Fragment);
        var st = rc == 0 ? Native.vlqt_res_wait(id, 20000) : Protocol.ResourceState.Failed;
        s.Check(st == Protocol.ResourceState.Ready, $"{what} bakes -> Ready ({st}, rc {rc})");
        return id;
    }

    private static void Run(Scenario s)
    {
        var shader = Bake(s, Code, "arrays shader");
        var gridShader = Bake(s, GridCode, "array of arrays shader");

        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt shader arrays test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var evBuf = new byte[1 << 16];
        var errors = new Dictionary<uint, string>(); // last EVENT_ERROR text per handle (empty = cleared)
        void Apply(string what)
        {
            var rc = Native.Apply(w, cmd.EndFrame());
            s.Check(rc == 0, $"{what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
            s.Pump(4);
        }
        string Err(uint handle)
        {
            int n = NativeCalls.Poll(w, evBuf);
            for (int at = 0; at < n;)
            {
                ushort ev = BitConverter.ToUInt16(evBuf, at), len = (ushort)BitConverter.ToUInt32(evBuf, at + 4);
                if (ev == Protocol.EventId.Error)
                    errors[BitConverter.ToUInt32(evBuf, at + 8)] = Encoding.UTF8.GetString(evBuf, at + 12, len - 4);
                at += (8 + len + 3) & ~3;
            }
            return errors.TryGetValue(handle, out var text) ? text : "";
        }
        void Gpu(bool ok, string what) => s.NeedsRhi(ok, what, "Shader needs a QRhi scenegraph");

        cmd.Clear();
        cmd.ClearColor(0, 0, 0, 1);
        cmd.Create(Fx, Protocol.ElementType.Shader);
        cmd.SetPlace(Fx, 50, 50, 400, 100);
        cmd.SetU64(Fx, Protocol.PropertyId.FragmentShader, shader);
        cmd.Reparent(Fx, 0, 0);
        cmd.Bind(Fx, HFx);
        cmd.Create(Plain, Protocol.ElementType.Shader);
        cmd.SetPlace(Plain, 50, 250, 400, 100);
        cmd.SetU64(Plain, Protocol.PropertyId.FragmentShader, shader);
        cmd.Reparent(Plain, 0, 1);
        cmd.Bind(Plain, HPlain);
        cmd.Create(Grid, Protocol.ElementType.Shader);
        cmd.SetPlace(Grid, 500, 50, 100, 100);
        cmd.SetU64(Grid, Protocol.PropertyId.FragmentShader, gridShader);
        cmd.Reparent(Grid, 0, 2);
        cmd.Bind(Grid, HGrid);
        Apply("scene");

        // --- 1) full spreads ---
        cmd.Clear();
        cmd.BeginUniforms(Fx, Protocol.UniformSet.Clear);
        cmd.UniformF32("gain", 1);
        // Ten values for eight members: the last two are dropped.
        cmd.UniformListF32("weights", Protocol.ValueType.F32, [0.2f, 0.4f, 0.6f, 0.8f, 1f, 0f, 0.5f, 0.3f, 1f, 1f]);
        // Straight alpha on the wire: 0.5 alpha makes (0.5, 0, 0) premultiplied, drawn over black.
        cmd.UniformListF32("colors", Protocol.ValueType.Color, [1, 0, 0, 1, 1, 0, 0, 0.5f, 0, 0, 1, 1]);
        cmd.EndUniforms();
        Apply("full spreads");
        Gpu(Err(HFx).Length == 0, $"full spreads without an error ('{Err(HFx)}')");
        using (var a = s.Grab(w, "shader-arrays_full.png"))
        {
            var expected = new[] { 51, 102, 153, 204, 255, 0, 128, 77 };
            for (int k = 0; k < 8; k++)
                Gpu(Near(Weight(a, k), expected[k], expected[k], expected[k]), $"weights[{k}] = {expected[k] / 255f:F2} ({Weight(a, k)})");
            Gpu(Near(ColorBand(a, 0), 255, 0, 0), $"colors[0] red ({ColorBand(a, 0)})");
            Gpu(Near(ColorBand(a, 1), 128, 0, 0), $"colors[1] red with alpha 0.5 is premultiplied ({ColorBand(a, 1)})");
            Gpu(Near(ColorBand(a, 2), 0, 0, 255), $"colors[2] blue ({ColorBand(a, 2)})");
        }

        // --- 2) short spreads: the missing elements are 0, no error for a different length ---
        cmd.Clear();
        cmd.BeginUniforms(Fx, 0);
        cmd.UniformListF32("weights", Protocol.ValueType.F32, [1f, 1f, 1f]);
        cmd.UniformListF32("colors", Protocol.ValueType.Color, [0, 1, 0, 1]);
        cmd.EndUniforms();
        Apply("short spreads");
        Gpu(Err(HFx).Length == 0, $"short spreads without an error ('{Err(HFx)}')");
        using (var a = s.Grab(w, "shader-arrays_short.png"))
        {
            for (int k = 0; k < 8; k++)
                Gpu(Near(Weight(a, k), k < 3 ? 255 : 0, k < 3 ? 255 : 0, k < 3 ? 255 : 0), $"short spread: weights[{k}] is {(k < 3 ? "1" : "0")} ({Weight(a, k)})");
            Gpu(Near(ColorBand(a, 0), 0, 255, 0), $"short spread: colors[0] green ({ColorBand(a, 0)})");
            Gpu(Near(ColorBand(a, 1), 0, 0, 0) && Near(ColorBand(a, 2), 0, 0, 0), $"short spread: colors[1] and [2] are 0 ({ColorBand(a, 1)}, {ColorBand(a, 2)})");
        }
        // An empty spread zeroes the array.
        cmd.Clear();
        cmd.BeginUniforms(Fx, 0);
        cmd.UniformListF32("weights", Protocol.ValueType.F32, []);
        cmd.EndUniforms();
        Apply("empty spread");
        using (var a = s.Grab(w, "shader-arrays_empty.png"))
            Gpu(Near(Weight(a, 0), 0, 0, 0) && Near(Weight(a, 2), 0, 0, 0), $"an empty spread zeroes the array ({Weight(a, 0)}, {Weight(a, 2)})");

        // --- 3) wrong kinds ---
        cmd.Clear();
        cmd.BeginUniforms(Plain, Protocol.UniformSet.Clear);
        cmd.UniformF32("weights", 1);
        cmd.EndUniforms();
        Apply("single value for an array");
        var text = Err(HPlain);
        Gpu(text.Contains("'weights'") && text.Contains("array of 8 float") && text.Contains("use a spread"), $"single value for an array -> error ('{text}')");

        cmd.Clear();
        cmd.BeginUniforms(Plain, Protocol.UniformSet.Clear);
        cmd.UniformListF32("gain", Protocol.ValueType.F32, [1f, 2f]);
        cmd.EndUniforms();
        Apply("spread for a plain member");
        text = Err(HPlain);
        Gpu(text.Contains("'gain'") && text.Contains("not an array"), $"spread for a plain member -> error ('{text}')");

        cmd.Clear();
        cmd.BeginUniforms(Plain, Protocol.UniformSet.Clear);
        cmd.UniformListF32("colors", Protocol.ValueType.Vec2, [1f, 2f, 3f, 4f]);
        cmd.EndUniforms();
        Apply("wrong element type");
        text = Err(HPlain);
        Gpu(text.Contains("'colors'") && text.Contains("array of 3 vec4") && text.Contains("Vector2"), $"spread of Vector2 for vec4[3] -> error ('{text}')");

        cmd.Clear();
        cmd.BeginUniforms(Plain, Protocol.UniformSet.Clear);
        cmd.UniformF32("gain", 1);
        cmd.UniformListF32("weights", Protocol.ValueType.F32, [1f]);
        cmd.EndUniforms();
        Apply("correction");
        Gpu(Err(HPlain).Length == 0, $"a valid full send clears the error ('{Err(HPlain)}')");

        cmd.Clear();
        cmd.BeginUniforms(Grid, Protocol.UniformSet.Clear);
        cmd.UniformListF32("grid", Protocol.ValueType.F32, [1f, 1f, 1f, 1f]);
        cmd.EndUniforms();
        Apply("array of arrays");
        text = Err(HGrid);
        Gpu(text.Contains("'grid'") && text.Contains("arrays of arrays"), $"array of arrays -> error ('{text}')");

        // --- 4) the same arrays in a SHADER link of an effect chain ---
        cmd.Clear();
        cmd.Create(Chained, Protocol.ElementType.Rectangle);
        cmd.SetPlace(Chained, 50, 250, 400, 100);
        cmd.SetColor(Chained, Protocol.PropertyId.Color, 1, 1, 1, 1);
        cmd.Reparent(Chained, 0, 3);
        cmd.Bind(Chained, HChained);
        cmd.Destroy(Plain);
        cmd.BeginEffectChain(Chained);
        cmd.BeginEffectChainLink(Protocol.EffectTemplate.Single, [shader], 0, 0, 0, 0, 0);
        cmd.UniformF32("gain", 1);
        cmd.UniformListF32("weights", Protocol.ValueType.F32, [0.2f, 0.4f, 0.6f, 0.8f, 1f, 0f, 0.5f, 0.3f]);
        cmd.UniformListF32("colors", Protocol.ValueType.Color, [1, 0, 0, 1, 1, 0, 0, 0.5f, 0, 0, 1, 1]);
        cmd.EndLink();
        cmd.EndEffectChain();
        Apply("chain link with spreads");
        Gpu(Err(HChained).Length == 0, $"chain link with spreads without an error ('{Err(HChained)}')");
        using (var a = s.Grab(w, "shader-arrays_chain.png"))
        {
            var expected = new[] { 51, 102, 153, 204, 255, 0, 128, 77 };
            for (int k = 0; k < 8; k++)
                Gpu(Near(Weight(a, k, 250), expected[k], expected[k], expected[k]), $"chain: weights[{k}] = {expected[k] / 255f:F2} ({Weight(a, k, 250)})");
            Gpu(Near(ColorBand(a, 1, 250), 128, 0, 0), $"chain: colors[1] premultiplied ({ColorBand(a, 1, 250)})");
            Gpu(Near(ColorBand(a, 2, 250), 0, 0, 255), $"chain: colors[2] blue ({ColorBand(a, 2, 250)})");
        }
        cmd.Clear();
        cmd.BeginEffectChain(Chained);
        cmd.BeginEffectChainLink(Protocol.EffectTemplate.Single, [shader], 0, 0, 0, 0, 0);
        cmd.UniformF32("gain", 1);
        cmd.UniformF32("weights", 1);
        cmd.EndLink();
        cmd.EndEffectChain();
        Apply("chain link with a single value for an array");
        text = Err(HChained);
        Gpu(text.Contains("'weights'") && text.Contains("use a spread"), $"chain: single value for an array -> error ('{text}')");

        cmd.Clear();
        cmd.Destroy(Fx);
        cmd.Destroy(Grid);
        cmd.Destroy(Chained);
        Apply("destroy");
        Native.vlqt_scene_destroy(w);
        Native.vlqt_res_release(shader);
        Native.vlqt_res_release(gridShader);
        s.Pump(2);
    }
}
