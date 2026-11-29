using System;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Diagnostics;
using VL.Lib.Collections;
using VL.Qt.Elements;
using VL.Qt.Shaders;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Shaders
{
    /// <summary>Shader node factory: names, scan of qtshaders/, layout of a node, uniform spread. No QtNative, no vvvv.</summary>
    public class ShaderNodeFactoryTests
    {
        private const string fragmentSource = @"// @category Qt.Test
// @summary Splits the channels.
#version 440
layout(location = 0) in vec2 qt_TexCoord0;
layout(location = 0) out vec4 fragColor;
layout(std140, binding = 0) uniform buf {
    mat4 qt_Matrix;
    float qt_Opacity;
    float amount; // @default 0.5 @max 1
    vec2 size;
    vec4 tint; // @color
};
layout(binding = 1) uniform sampler2D source;
void main() { fragColor = texture(source, qt_TexCoord0) * tint * amount * qt_Opacity; }
";

        private const string reflection = "ok\nuniform qt_Matrix mat4 0\nuniform qt_Opacity float 0\nuniform amount float 0\nuniform size vec2 0\nuniform tint vec4 0\nsampler source 1\n";

        private string _dir = null!;

        [SetUp]
        public void CreateDir()
        {
            _dir = Path.Combine(Path.GetTempPath(), "vlqt-shadernodes-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void DeleteDir() => Directory.Delete(_dir, recursive: true);

        private string Write(string relativePath, string content)
        {
            var path = Path.Combine(_dir, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
            return path;
        }

        // --- names ---

        [Test]
        public void FullName_HasVariantInParentheses()
        {
            var f = new ShaderFile("x", null, "Glitch", "RGB", ShaderNodeFactory.DefaultCategory, null, null);
            Assert.That(f.FullName, Is.EqualTo("Glitch (RGB)"));
            Assert.That((f with { Version = null }).FullName, Is.EqualTo("Glitch"));
        }

        // --- scan ---

        [Test]
        public void Scan_PairsVertex_ReadsHead_MarksDuplicates()
        {
            Write("Glitch_RGB.frag", fragmentSource);
            Write("Glitch_RGB.vert", "#version 440\n");
            Write("Lonely.vert", "#version 440\n");
            Write("notes.txt", "x");
            Write("Plain.frag", "#version 440\nvoid main() {}\n");
            var a = Write("Twice.frag", "#version 440\n");
            var b = Write(Path.Combine("sub", "deeper", "Twice.frag"), "#version 440\n");

            var files = ShaderNodeFactory.Scan(_dir);

            Assert.That(files.Select(f => f.FullName), Is.EquivalentTo(new[] { "Glitch (RGB)", "Plain", "Twice", "Twice" }));
            var glitch = files.Single(f => f.Name == "Glitch");
            Assert.That(glitch.VertexPath, Is.EqualTo(Path.Combine(_dir, "Glitch_RGB.vert")));
            Assert.That(glitch.Category, Is.EqualTo("Qt.Test"));
            Assert.That(glitch.Summary, Is.EqualTo("Splits the channels."));
            Assert.That(glitch.DuplicateError, Is.Null);

            var plain = files.Single(f => f.Name == "Plain");
            Assert.That(plain.VertexPath, Is.Null);
            Assert.That(plain.Category, Is.EqualTo("Qt.Elements.Shaders"));

            foreach (var twice in files.Where(f => f.Name == "Twice"))
            {
                Assert.That(twice.DuplicateError, Does.Contain(a));
                Assert.That(twice.DuplicateError, Does.Contain(b));
            }
        }

        [Test]
        public void Watcher_CountsOnlyShaderFiles()
        {
            static FileSystemEventArgs E(WatcherChangeTypes t, string name) => new(t, "c:\\x", name);
            Assert.That(ShaderNodeFactory.IsNewOrDeletedShaderFile(E(WatcherChangeTypes.Created, "a.frag")));
            Assert.That(ShaderNodeFactory.IsNewOrDeletedShaderFile(E(WatcherChangeTypes.Deleted, "sub\\a.vert")));
            Assert.That(ShaderNodeFactory.IsNewOrDeletedShaderFile(E(WatcherChangeTypes.Created, "a.frag~tmp")), Is.False);
            Assert.That(ShaderNodeFactory.IsNewOrDeletedShaderFile(E(WatcherChangeTypes.Changed, "a.frag")), Is.False);
            Assert.That(ShaderNodeFactory.IsNewOrDeletedShaderFile(new RenamedEventArgs(WatcherChangeTypes.Renamed, "c:\\x", "a.frag", "New.txt")));
            Assert.That(ShaderNodeFactory.IsNewOrDeletedShaderFile(new RenamedEventArgs(WatcherChangeTypes.Renamed, "c:\\x", "a.bak", "a.frag")));
            Assert.That(ShaderNodeFactory.IsNewOrDeletedShaderFile(new RenamedEventArgs(WatcherChangeTypes.Renamed, "c:\\x", "a.bak", "a.tmp")), Is.False);
        }

        // --- layout (fake reflection) ---

        private ShaderLayout Load(string source, string reflectionText)
        {
            var path = Write("Test.frag", source);
            var file = new ShaderFile(path, null, "Test", null, ShaderNodeFactory.DefaultCategory, null, null);
            return ShaderLayout.From(ShaderSource.Load(file, (_, _) => ShaderReflection.Parse(reflectionText)), file);
        }

        [Test]
        public void Layout_PinsFromModel_TakenNameGetsNumber()
        {
            var layout = Load(fragmentSource, reflection);

            Assert.That(layout.HasInput);
            Assert.That(layout.Pins.Select(p => p.Name), Is.EqualTo(new[] { "Amount", "Size 2", "Tint" }));
            Assert.That(layout.Pins[1].UniformName, Is.EqualTo("size"));
            Assert.That(layout.Summary, Is.EqualTo("Splits the channels."));
            Assert.That(layout.FragmentSource, Is.EqualTo(fragmentSource));
            var warning = layout.Messages.Single();
            Assert.That(warning.Type, Is.EqualTo(MessageType.Warning));
            Assert.That(warning.Text, Does.Contain("'size'").And.Contain("Size 2"));
        }

        [Test]
        public void Layout_CompileError_OnlyFixedPins_KeepsInput()
        {
            var layout = Load(fragmentSource, "error\nfragment code, line 9: 'amount' : syntax error\n");

            Assert.That(layout.Pins, Is.Empty);
            Assert.That(layout.HasInput, "Input survives a typo (regex on the source)");
            var error = layout.Messages.Single();
            Assert.That(error.Type, Is.EqualTo(MessageType.Error));
            Assert.That(error.Text, Does.Contain("line 9"));
        }

        [Test]
        public void Layout_ReflectThrows_IsNodeError()
        {
            var path = Write("Test.frag", "#version 440\n");
            var file = new ShaderFile(path, null, "Test", null, ShaderNodeFactory.DefaultCategory, null, null);
            var layout = ShaderLayout.From(ShaderSource.Load(file, (_, _) => throw new DllNotFoundException("vlqt.dll")), file);
            Assert.That(layout.Messages.Single().Type, Is.EqualTo(MessageType.Error));
            Assert.That(layout.HasInput, Is.False);
        }

        [Test]
        public void Layout_MissingFile_IsNodeError()
        {
            var file = new ShaderFile(Path.Combine(_dir, "Gone.frag"), null, "Gone", null, ShaderNodeFactory.DefaultCategory, "s", "dup");
            var layout = ShaderLayout.From(ShaderSource.Load(file, (_, _) => throw new InvalidOperationException("not reached")), file);
            Assert.That(layout.Messages.Select(m => m.Type), Is.EqualTo(new[] { MessageType.Error, MessageType.Error }));
            Assert.That(layout.Messages[0].Text, Is.EqualTo("dup"));
            Assert.That(layout.Pins, Is.Empty);
        }

        // --- uniforms ---

        [Test]
        public void Uniforms_FromDefaults_RebuiltOnlyOnChange()
        {
            var layout = Load(fragmentSource, reflection);
            var uniforms = new ShaderUniforms(layout.Pins);

            var first = uniforms.Update();
            Assert.That(first.Select(u => u.Name), Is.EqualTo(new[] { "amount", "size", "tint" }));
            Assert.That(first[0].Numbers.M11, Is.EqualTo(0.5f));
            Assert.That(first[2].ValueType, Is.EqualTo(Protocol.ValueType.Color));
            Assert.That(first[2].Numbers.M14, Is.EqualTo(1f), "@color without @default is white");
            Assert.That(uniforms.Update(), Is.SameAs(first), "nothing changed");

            ((IVLPin<float>)uniforms.Pins[0]).Value = 0.5f;
            Assert.That(uniforms.Update(), Is.SameAs(first), "same value");

            ((IVLPin<Vector2>)uniforms.Pins[1]).Value = new Vector2(3, 4);
            var second = uniforms.Update();
            Assert.That(second, Is.Not.SameAs(first));
            Assert.That(second[1].Numbers.M12, Is.EqualTo(4f));
            Assert.That(second[0], Is.SameAs(first[0]), "unchanged uniforms are reused");
        }

        [Test]
        public void Uniforms_ArrayPin_SendsListAndRebuildsOnNewSpread()
        {
            const string source = "#version 440\nlayout(std140, binding = 0) uniform buf {\n    mat4 qt_Matrix;\n    float qt_Opacity;\n    float weights[4];\n    vec4 cols[2]; // @color\n};\n";
            const string arrays = "ok\nuniform qt_Matrix mat4 0\nuniform qt_Opacity float 0\nuniform weights float 4\nuniform cols vec4 2\nsampler source 1\n";
            var layout = Load(source, arrays);
            var uniforms = new ShaderUniforms(layout.Pins);

            var first = uniforms.Update();
            Assert.That(first.Select(u => (u.Name, u.ValueType, u.ElementType)), Is.EqualTo(new[]
            {
                ("weights", Protocol.ValueType.List, Protocol.ValueType.F32),
                ("cols", Protocol.ValueType.List, Protocol.ValueType.Color),
            }));
            Assert.That(first[0].Items!.Count, Is.EqualTo(0), "default: the empty spread");
            Assert.That(uniforms.Update(), Is.SameAs(first), "nothing changed");

            var weights = new[] { 1f, 2f, 3f }.ToSpread();
            ((IVLPin<Spread<float>>)uniforms.Pins[0]).Value = weights;
            var second = uniforms.Update();
            Assert.That(second, Is.Not.SameAs(first));
            Assert.That(second[0].Items, Is.SameAs(weights));
            Assert.That(second[1], Is.SameAs(first[1]), "unchanged uniforms are reused");
            Assert.That(uniforms.Update(), Is.SameAs(second), "same spread again");
        }

        [Test]
        public void Description_ArrayPin_IsSpreadWithEmptyDefault()
        {
            const string source = "#version 440\nlayout(std140, binding = 0) uniform buf {\n    mat4 qt_Matrix;\n    float qt_Opacity;\n    float weights[4];\n};\n";
            var layout = Load(source, "ok\nuniform qt_Matrix mat4 0\nuniform qt_Opacity float 0\nuniform weights float 4\n");
            var pin = ShaderDescription.Inputs(layout).Single(i => i.Name == "Weights");
            Assert.That(pin.Type, Is.EqualTo(typeof(Spread<float>)));
            Assert.That(pin.DefaultValue, Is.SameAs(Spread<float>.Empty));
        }

        // The pin texts that generated shader nodes share with the element nodes come from CommonPins.xml (written once).
        [Test]
        public void Description_CommonPinHelp_IsTheSharedText()
        {
            var layout = Load(fragmentSource, reflection);
            var inputs = ShaderDescription.Inputs(layout).ToDictionary(i => i.Name, i => ((IInfo)i).Summary);
            foreach (var (pin, name) in new[] { ("Transform", "transform"), ("Anchor", "anchor"), ("Debug", "debug"), ("Interaction", "interaction"), ("Effect", "effect"), ("Enabled", "enabled") })
                Assert.That(inputs[pin], Is.EqualTo(CommonPinsXml.Param("element", name)), pin);
            var outputs = ShaderDescription.Outputs.ToDictionary(o => o.Name, o => ((IInfo)o).Summary);
            Assert.That(outputs["Measured Size"], Is.EqualTo(CommonPinsXml.Param("element", "measuredSize")));
            Assert.That(outputs["Scene Bounds"], Is.EqualTo(CommonPinsXml.Param("element", "sceneBounds")));
        }

        [Test]
        public void Instance_InputPinsMatchDescriptionOrder()
        {
            var layout = Load(fragmentSource, reflection);
            using var instance = new ShaderInstance(new VL.Qt.Nodes.ShaderNode(null, new RecordingMessages().Errors), layout);
            // Same count, order and type as the description (Input + Input Sampler + 3 uniforms + 12 fixed pins; 4 outputs).
            Assert.That(instance.Inputs.Select(PinType), Is.EqualTo(ShaderDescription.Inputs(layout).Select(d => d.Type)));
            Assert.That(instance.Outputs.Select(PinType), Is.EqualTo(ShaderDescription.Outputs.Select(d => d.Type)));
            Assert.That(ShaderDescription.Inputs(layout).Count, Is.EqualTo(1 + 1 + 3 + 12));
            Assert.That(ShaderDescription.Inputs(layout).Select(d => d.Name).Take(5), Is.EqualTo(new[] { "Input", "Input Sampler", "Amount", "Size 2", "Tint" }));

            static Type PinType(IVLPin pin) => pin.GetType().GetInterfaces()
                .Single(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IVLPin<>)).GetGenericArguments()[0];
        }

        [Test]
        public void Description_IsNotFragmented_SoVvvvCallsUpdate()
        {
            // vvvv calls IVLNode.Update only for non-fragmented descriptions; fragmented ones never update and Output stays null.
            var path = Write("Glitch.frag", fragmentSource);
            var file = new ShaderFile(path, null, "Glitch", null, ShaderNodeFactory.DefaultCategory, null, null);
            var description = ShaderDescription.New(new FakeFactory(), file, NullLogger.Instance, new ShaderSourceCache(NullLogger.Instance));
            Assert.That(description.Fragmented, Is.False);
        }

        // --- keep the last good pins ---

        [Test]
        public void SourceCache_CompileErrorAfterGoodVersion_KeepsLastGoodPinsAndSource()
        {
            var path = Write("Glitch.frag", fragmentSource);
            var file = new ShaderFile(path, null, "Glitch", null, ShaderNodeFactory.DefaultCategory, null, null, IsFilter: true);
            var broken = false;
            var cache = new ShaderSourceCache(NullLogger.Instance, (_, _) => ShaderReflection.Parse(broken ? "error\nfragment code, line 9: 'amount' : syntax error\n" : reflection));

            var good = ShaderLayout.From(cache.Get(file), file);
            var goodEffect = ShaderEffectLayout.From(cache.Get(file), file);
            Assert.That(good.Pins, Is.Not.Empty);

            broken = true;
            File.WriteAllText(path, fragmentSource + "// typo\n");
            File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(2));
            var element = ShaderLayout.From(cache.Get(file), file);
            var effect = ShaderEffectLayout.From(cache.Get(file), file);

            Assert.That(element.Pins, Is.EqualTo(good.Pins));
            Assert.That(effect.Pins, Is.EqualTo(goodEffect.Pins));
            Assert.That(element.FragmentSource, Is.EqualTo(good.FragmentSource), "the instance keeps drawing the last good source");
            Assert.That(element.HasInput, Is.EqualTo(good.HasInput));
            foreach (var messages in new[] { element.Messages, effect.Messages })
            {
                Assert.That(messages.Single(m => m.Type == MessageType.Error).Text, Does.Contain("line 9"));
                Assert.That(messages.Select(m => m.Text), Does.Contain(VL.Qt.NodeFactories.LastGood<ShaderSource>.KeptNote));
            }
            Assert.That(effect.Padding, Is.EqualTo(goodEffect.Padding));
        }

        [Test]
        public void SourceCache_FixedAfterCompileError_ShowsTheNewVersionWithoutErrors()
        {
            var path = Write("Glitch.frag", fragmentSource);
            var file = new ShaderFile(path, null, "Glitch", null, ShaderNodeFactory.DefaultCategory, null, null);
            var broken = false;
            var cache = new ShaderSourceCache(NullLogger.Instance, (_, _) => ShaderReflection.Parse(broken ? "error: syntax error\n" : reflection));
            cache.Get(file);

            broken = true;
            File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(2));
            Assert.That(ShaderLayout.From(cache.Get(file), file).Messages, Is.Not.Empty);

            broken = false;
            File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(4));
            var fixedLayout = ShaderLayout.From(cache.Get(file), file);
            Assert.That(fixedLayout.Messages.Where(m => m.Type == MessageType.Error), Is.Empty);
            Assert.That(fixedLayout.Pins, Is.Not.Empty);
        }

        [Test]
        public void SourceCache_UnreadableFileAfterGoodVersion_KeepsLastGoodPins()
        {
            var path = Write("Glitch.frag", fragmentSource);
            var file = new ShaderFile(path, null, "Glitch", null, ShaderNodeFactory.DefaultCategory, null, null);
            var cache = new ShaderSourceCache(NullLogger.Instance, (_, _) => ShaderReflection.Parse(reflection));
            var good = ShaderLayout.From(cache.Get(file), file);

            // A new version (last-write time) that is locked by the editor that saves it.
            File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(2));
            using var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            var kept = ShaderLayout.From(cache.Get(file), file);

            Assert.That(kept.Pins, Is.EqualTo(good.Pins));
            Assert.That(kept.Messages.Single(m => m.Type == MessageType.Error).Text, Does.Contain("Could not read"));
        }

        [Test]
        public void SourceCache_CompileErrorWithoutGoodVersion_IsTheCurrentBehaviour()
        {
            var path = Write("Glitch.frag", fragmentSource);
            var file = new ShaderFile(path, null, "Glitch", null, ShaderNodeFactory.DefaultCategory, null, null);
            var cache = new ShaderSourceCache(NullLogger.Instance, (_, _) => ShaderReflection.Parse("error: syntax error\n"));
            var layout = ShaderLayout.From(cache.Get(file), file);
            Assert.That(layout.Pins, Is.Empty);
            Assert.That(layout.Messages.Select(m => m.Text), Does.Not.Contain(VL.Qt.NodeFactories.LastGood<ShaderSource>.KeptNote));
        }

        // --- source cache ---

        [Test]
        public void SourceCache_FilterFile_ReflectsOncePerStageAndVersion()
        {
            var path = Write("Glitch.frag", fragmentSource);
            var vertex = Write("Glitch.vert", "#version 440\nvoid main() {}\n");
            var file = new ShaderFile(path, vertex, "Glitch", null, ShaderNodeFactory.DefaultCategory, null, null, IsFilter: true);
            var reflections = 0;
            var cache = new ShaderSourceCache(NullLogger.Instance, (_, _) => { reflections++; return ShaderReflection.Parse(reflection); });

            // The element node and the chain node of the file both ask for the source.
            var element = ShaderLayout.From(cache.Get(file), file);
            var effect = ShaderEffectLayout.From(cache.Get(file), file);
            Assert.That(reflections, Is.EqualTo(2), "one for the .frag, one for the .vert");
            Assert.That(element.Pins, Is.Not.Empty);
            Assert.That(effect.Pins, Is.Not.Empty);

            File.WriteAllText(path, fragmentSource + "// changed\n");
            File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(2));
            cache.Get(file);
            cache.Get(file);
            Assert.That(reflections, Is.EqualTo(4), "a new version reflects again, once");
        }

        [Test]
        public void SourceCache_UnreadableFile_IsNotRemembered()
        {
            var file = new ShaderFile(Path.Combine(_dir, "Missing.frag"), null, "Missing", null, ShaderNodeFactory.DefaultCategory, null, null);
            var cache = new ShaderSourceCache(NullLogger.Instance, (_, _) => ShaderReflection.Parse(reflection));
            Assert.That(cache.Get(file).ReadError, Is.Not.Null);

            Write("Missing.frag", fragmentSource);
            Assert.That(cache.Get(file).ReadError, Is.Null);
        }

        [Test]
        public void SourceCache_LogOnce_SameTextOfAVersionIsLoggedOnce()
        {
            var path = Write("Broken.frag", fragmentSource);
            var file = new ShaderFile(path, null, "Broken", null, ShaderNodeFactory.DefaultCategory, null, null);
            var logger = new CountingLogger();
            var cache = new ShaderSourceCache(logger, (_, _) => ShaderReflection.Parse("error: syntax error\n"));

            var element = ShaderLayout.From(cache.Get(file), file);
            var effect = ShaderEffectLayout.From(cache.Get(file), file);
            cache.LogOnce(file, element.Messages);
            cache.LogOnce(file, effect.Messages);
            Assert.That(element.Messages, Is.Not.Empty);
            Assert.That(logger.Errors, Is.EqualTo(1), "the compile error of both nodes");
        }

        private sealed class CountingLogger : Microsoft.Extensions.Logging.ILogger
        {
            public int Errors { get; private set; }
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
            public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (logLevel == Microsoft.Extensions.Logging.LogLevel.Error)
                    Errors++;
            }
        }

        private sealed class FakeFactory : IVLNodeDescriptionFactory
        {
            public string Identifier => "Test";
            public System.Collections.Immutable.ImmutableArray<IVLNodeDescription> NodeDescriptions => default;
            public IObservable<object> Invalidated => System.Reactive.Linq.Observable.Never<object>();
            public IVLNodeDescriptionFactory? ForPath(string path) => null;
            public void Export(ExportContext exportContext) { }
        }
    }
}
