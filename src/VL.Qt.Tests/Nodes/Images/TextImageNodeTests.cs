using System;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Images;
using VL.Qt.Nodes;
using VL.Qt.Tests.Support;
using Image = VL.Qt.Elements.Image;

namespace VL.Qt.Tests.Nodes.Images
{
    using Interaction = VL.Qt.Elements.Interaction;
    /// <summary>Text and Image nodes: defaults, change detection, outputs. The shared core is covered by RectangleNodeTests.</summary>
    public class TextImageNodeTests
    {
        private static readonly Vector2 DefaultSize = new(1, 1);
        private static readonly IDisposable NoWarning = new Nop();
        private sealed class Nop : IDisposable { public void Dispose() { } }

        private TextNode _text = null!;
        private ImageNode _image = null!;

        [SetUp]
        public void SetUp()
        {
            _text = new TextNode(new RecordingMessages().Errors);
            _image = new ImageNode(new RecordingMessages().Errors);
        }

        [TearDown]
        public void TearDown() { _text.Dispose(); _image.Dispose(); }

        private Element UpdateImage(QtImage? image = null, FillMode fill = FillMode.Stretch, bool smooth = true)
            => (Element)_image.Update(DefaultSize, default, RectangleAnchor.Center, image, fill, smooth, 1, false, false, null, null, true, out _, out _);

        private static QtImage NewImage(ulong id) => new(new QtResource(id));

        [Test]
        public void Text_Defaults_WithFeedback()
        {
            var t = (Text)_text.UpdateText().Element;
            Assert.That(t.Size, Is.EqualTo(DefaultSize));
            Assert.That(t.Content, Is.EqualTo("Text"));
            Assert.That(t.FontFamily, Is.EqualTo(""));
            Assert.That(t.FontSize, Is.EqualTo(Text.DefaultFontSize));
            Assert.That(t.Color, Is.EqualTo(Color4.White));
            Assert.That(t.Transform, Is.EqualTo(Matrix.Identity));
            Assert.That(t.Feedback.Feedback, Is.SameAs(_text.Core.Feedback));
        }

        [Test]
        public void Text_NullStrings_BecomeEmpty()
        {
            var e = (Text)_text.UpdateText(text: null!, fontFamily: null!).Element;
            Assert.That(e.Content, Is.EqualTo(""));
            Assert.That(e.FontFamily, Is.EqualTo(""));
        }

        [Test]
        public void Text_UnchangedInputs_SameInstance_NoAllocation()
        {
            var a = _text.UpdateText(text: "Hello", fontFamily: "Arial").Element;
            Assert.That(_text.UpdateText(text: "Hello", fontFamily: "Arial").Element, Is.SameAs(a));
            // equal but not reference-identical strings are unchanged too
            Assert.That(_text.UpdateText(text: new string("Hello".AsSpan()), fontFamily: new string("Arial".AsSpan())).Element, Is.SameAs(a));

            for (int i = 0; i < 100; i++) _text.UpdateText(text: "Hello", fontFamily: "Arial");
            Assert.That(Allocations.Fewest(() => _text.UpdateText(text: "Hello", fontFamily: "Arial")), Is.EqualTo(0));
        }

        [Test]
        public void Text_EachChangedInput_NewDescription()
        {
            var last = _text.UpdateText().Element;
            void Changed(Element e, Func<Text, bool> check, string what)
            {
                Assert.That(e, Is.Not.SameAs(last), what);
                Assert.That(check((Text)e), Is.True, what);
                last = e;
            }

            Changed(_text.UpdateText(text: "Other").Element, t => t.Content == "Other", "text");
            Changed(_text.UpdateText(fontFamily: "Arial").Element, t => t.FontFamily == "Arial", "family");
            Changed(_text.UpdateText(fontSize: 0.2f).Element, t => t.FontSize == 0.2f, "fontSize");
            Changed(_text.UpdateText(weight: 700).Element, t => t.Weight == 700, "weight");
            Changed(_text.UpdateText(italic: true).Element, t => t.Italic, "italic");
            Changed(_text.UpdateText(color: Color4.Black).Element, t => t.Color == Color4.Black, "color");
            Changed(_text.UpdateText(horizontalAlignment: TextHorizontalAlignment.Center).Element, t => t.HAlign == TextHorizontalAlignment.Center, "h");
            Changed(_text.UpdateText(verticalAlignment: VerticalAlignment.Bottom).Element, t => t.VAlign == VerticalAlignment.Bottom, "v");
            Changed(_text.UpdateText(wrap: TextWrap.WordWrap).Element, t => t.Wrap == TextWrap.WordWrap, "wrap");
            Changed(_text.UpdateText(elide: TextElide.Right).Element, t => t.Elide == TextElide.Right, "elide");
            Changed(_text.UpdateText(lineHeight: 1.5f).Element, t => t.LineHeight == 1.5f, "lineHeight");
            Changed(_text.UpdateText(letterSpacing: 0.01f).Element, t => t.LetterSpacing == 0.01f, "letterSpacing");
            Changed(_text.UpdateText(autofit: TextAutofit.Fit).Element, t => t.Autofit == TextAutofit.Fit, "autofit");
            Changed(_text.UpdateText(renderType: TextRenderType.Curve).Element, t => t.RenderType == TextRenderType.Curve, "renderType");
            Changed(_text.UpdateText(size: new Vector2(3, 4)).Element, t => t.Size == new Vector2(3, 4), "size");
            var chain = new HoverNode(new RecordingMessages().Errors).Update(null, null);
            Changed(_text.UpdateText(interaction: chain).Element, t => ReferenceEquals(t.Interaction, chain), "interaction");
        }

        [Test]
        public void Text_MeasuredSize_FromFeedback()
        {
            _text.UpdateText();
            _text.Core.Feedback[0].MeasuredSize = new Vector2(0.5f, 0.15f);
            var measured = _text.UpdateText().MeasuredSize;
            Assert.That(measured, Is.EqualTo(new Vector2(0.5f, 0.15f)));
        }

        [Test]
        public void Image_Defaults_WithFeedback()
        {
            var i = (Image)UpdateImage();
            Assert.That(i.Size, Is.EqualTo(DefaultSize));
            Assert.That(i.Source, Is.Null);
            Assert.That(i.FillMode, Is.EqualTo(FillMode.Stretch));
            Assert.That(i.Smooth, Is.True);
            Assert.That(i.Feedback.Feedback, Is.SameAs(_image.Core.Feedback));
        }

        [Test]
        public void Image_UnchangedInputs_SameInstance_NoAllocation_ImageByReference()
        {
            var image = NewImage(1);
            var a = UpdateImage(image);
            Assert.That(UpdateImage(image), Is.SameAs(a), "same QtImage = unchanged");
            Assert.That(UpdateImage(NewImage(1)), Is.Not.SameAs(a), "another QtImage (same resource) = new image");

            void Call() => _image.Update(DefaultSize, default, RectangleAnchor.Center, image, FillMode.Stretch, true, 1,
                false, false, null, null, true, out _, out _);
            for (int k = 0; k < 100; k++) Call();
            Assert.That(Allocations.Fewest(Call), Is.EqualTo(0));
        }

        [Test]
        public void Image_EachChangedInput_NewDescription()
        {
            var last = UpdateImage();
            void Changed(Element e, Func<Image, bool> check, string what)
            {
                Assert.That(e, Is.Not.SameAs(last), what);
                Assert.That(check((Image)e), Is.True, what);
                last = e;
            }

            var x = NewImage(7);
            Changed(UpdateImage(x), i => i.Source == x, "image");
            Changed(UpdateImage(x, FillMode.Crop), i => i.FillMode == FillMode.Crop, "fillMode");
            Changed(UpdateImage(x, FillMode.Crop, false), i => !i.Smooth, "smooth");
            Changed(UpdateImage(), i => i.Source is null, "image cleared");
        }
    }
}
