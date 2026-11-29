using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using F = VL.Qt.Wire.Protocol.TextStyleField;

namespace VL.Qt.Tests.TextStyling
{
    /// <summary>TextStyleSheet, its node and the Text Style Sheet pin of Text: role styles go out as slots 1.. of SET_TEXT_STYLES.</summary>
    public class TextStyleSheetTests
    {
        private RecordingSink _sink = null!;
        private Reconciler _rec = null!;

        [SetUp]
        public void SetUp()
        {
            _sink = new RecordingSink();
            _rec = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        private void Frame(Element root, SpaceMapping? mapping = null)
        {
            _sink.Clear();
            _rec.Update(root, mapping ?? SpaceMapping.Default);
        }

        private static string[] Styles(RecordingSink sink) => sink.OfOp("TEXT_STYLES").ToArray();

        private static int Slot(TextRole role) => (int)role;

        [Test]
        public void Indexer_ReturnsTheStyleOfEveryRole()
        {
            var styles = Enum.GetValues<TextRole>().Where(r => r != TextRole.None).ToDictionary(r => r, _ => new TextStyle());
            var sheet = new TextStyleSheet
            {
                Strong = styles[TextRole.Strong], Emphasis = styles[TextRole.Emphasis],
                H1 = styles[TextRole.H1], H2 = styles[TextRole.H2], H3 = styles[TextRole.H3],
                H4 = styles[TextRole.H4], H5 = styles[TextRole.H5], H6 = styles[TextRole.H6],
                Code = styles[TextRole.Code], Link = styles[TextRole.Link],
                Quote = styles[TextRole.Quote], ListItem = styles[TextRole.ListItem],
            };

            foreach (var (role, style) in styles)
                Assert.That(sheet[role], Is.SameAs(style), role.ToString());
            Assert.That(sheet[TextRole.None], Is.Null);
            Assert.That(TextStyleSheet.Empty[TextRole.H1], Is.Null);
        }

        [Test]
        public void Node_NothingConnected_IsEmpty_SameInputs_SameInstance_ChangedInput_NewInstance()
        {
            using var node = new TextStyleSheetNode(null!);
            var h1 = new TextStyle { Weight = 800 };
            var a = node.Update(null, null, h1, null, null, null, null, null, null, null, null, null);
            Assert.That(a.H1, Is.SameAs(h1));
            Assert.That(a.Strong, Is.Null);
            Assert.That(node.Update(null, null, h1, null, null, null, null, null, null, null, null, null), Is.SameAs(a));
            var b = node.Update(null, null, h1, null, null, null, null, null, null, null, null, new TextStyle { Italic = true });
            Assert.That(b, Is.Not.SameAs(a));
            Assert.That(b.ListItem, Is.Not.Null);
            Assert.That(node.Update(null, null, null, null, null, null, null, null, null, null, null, null).H1, Is.Null);
        }

        [Test]
        public void Html_RoleSlotsGoOutInTheCommandOfSlotZero()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var sheet = new TextStyleSheet { H1 = new TextStyle { Weight = 900 }, Code = new TextStyle { Italic = true } };

            Frame(node.UpdateText(format: TextFormat.Html, style: new TextStyle { Weight = 300 }, textStyleSheet: sheet).Element);

            Assert.That(Styles(_sink), Is.EqualTo(new[]
            {
                $"TEXT_STYLES 1 0 0/{F.Weight}=i32(300) {Slot(TextRole.H1)}/{F.Weight}=i32(900) {Slot(TextRole.Code)}/{F.Italic}=bool(1)",
            }));
        }

        [Test]
        public void Html_RoleLengthsAreConvertedFromUnits()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var sheet = new TextStyleSheet { H2 = new TextStyle { FontSize = 0.2f, LetterSpacing = 0.05f } };

            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: sheet).Element);

            var map = SpaceMapping.Default;
            Assert.That(Styles(_sink), Is.EqualTo(new[]
            {
                $"TEXT_STYLES 1 0 {Slot(TextRole.H2)}/{F.FontSize}=f32({map.ToFontPixels(0.2f):R}) {Slot(TextRole.H2)}/{F.LetterSpacing}=f32({map.ToQt(0.05f):R})",
            }));
        }

        [Test]
        public void Html_RescaleWritesRoleLengthsAgain()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var sheet = new TextStyleSheet { H2 = new TextStyle { FontSize = 0.2f } };
            var first = new SpaceMapping(Space.PixelTopLeft, new Vector2(800, 600), 1f);
            var second = new SpaceMapping(Space.PixelTopLeft, new Vector2(800, 600), 2f);
            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: sheet).Element, first);

            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: sheet).Element, second);

            Assert.That(Styles(_sink), Is.EqualTo(new[]
            {
                $"TEXT_STYLES 1 0 {Slot(TextRole.H2)}/{F.FontSize}=f32({second.ToFontPixels(0.2f):R})",
            }));
        }

        [Test]
        public void Html_ChangedRoleSendsThatFieldOnly_UnchangedSheetSendsNothing()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: new TextStyleSheet
            {
                Strong = new TextStyle { Weight = 700 }, Link = new TextStyle { Underline = false },
            }).Element);

            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: new TextStyleSheet
            {
                Strong = new TextStyle { Weight = 700 }, Link = new TextStyle { Underline = true },
            }).Element);

            Assert.That(Styles(_sink), Is.EqualTo(new[] { $"TEXT_STYLES 1 0 {Slot(TextRole.Link)}/{F.Underline}=bool(1)" }));

            var same = new TextStyleSheet { Strong = new TextStyle { Weight = 700 } };
            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: same).Element);
            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: same).Element);
            Assert.That(_sink.Commands, Is.Empty);
        }

        [Test]
        public void Html_RoleSetThenUnset_SendsUnset()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: new TextStyleSheet
            {
                Emphasis = new TextStyle { Weight = 600, Italic = false },
            }).Element);

            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: new TextStyleSheet()).Element);

            Assert.That(Styles(_sink), Is.EqualTo(new[]
            {
                $"TEXT_STYLES 1 0 {Slot(TextRole.Emphasis)}/{F.Weight}=unset {Slot(TextRole.Emphasis)}/{F.Italic}=unset",
            }));

            // And the sheet pin disconnected altogether.
            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: new TextStyleSheet { H3 = new TextStyle { Weight = 500 } }).Element);
            Frame(node.UpdateText(format: TextFormat.Html).Element);
            Assert.That(Styles(_sink), Is.EqualTo(new[] { $"TEXT_STYLES 1 0 {Slot(TextRole.H3)}/{F.Weight}=unset" }));
        }

        [Test]
        public void PlainText_SendsNoRoleSlots_AlsoWhenTheSheetChanges()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var style = new TextStyle { Weight = 700 };

            Frame(node.UpdateText(style: style, textStyleSheet: new TextStyleSheet { H1 = new TextStyle { Weight = 900 } }).Element);
            Assert.That(Styles(_sink), Is.EqualTo(new[] { $"TEXT_STYLES 1 0 0/{F.Weight}=i32(700)" }));

            Frame(node.UpdateText(style: style, textStyleSheet: new TextStyleSheet { H1 = new TextStyle { Weight = 100 } }).Element);
            Assert.That(_sink.Commands, Is.Empty);
        }

        [Test]
        public void FormatSwitch_SendsTheWholeSheetToTheNewElement()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var sheet = new TextStyleSheet { H1 = new TextStyle { Weight = 900 } };
            Frame(node.UpdateText(textStyleSheet: sheet).Element);
            Assert.That(Styles(_sink), Is.Empty);

            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: sheet).Element);
            Assert.That(Styles(_sink), Is.EqualTo(new[] { $"TEXT_STYLES 1 0 {Slot(TextRole.H1)}/{F.Weight}=i32(900)" }));

            // Back to plain text and to Html again: the new element has an empty table, the sheet is sent in full again.
            Frame(node.UpdateText(textStyleSheet: sheet).Element);
            Assert.That(Styles(_sink), Is.Empty);
            Frame(node.UpdateText(format: TextFormat.Html, textStyleSheet: sheet).Element);
            Assert.That(Styles(_sink), Is.EqualTo(new[] { $"TEXT_STYLES 1 0 {Slot(TextRole.H1)}/{F.Weight}=i32(900)" }));
        }

        [Test]
        public void WriterWithClear_WritesSlotZeroAndEveryRoleSlot()
        {
            var sheet = new TextStyleSheet
            {
                Strong = new TextStyle { Weight = 700 }, ListItem = new TextStyle { Weight = 500 }, H6 = new TextStyle { Italic = true },
            };
            var w = new TextStyleWriter(_sink, 1, clear: true);
            w.Slot(0, new TextStyle { Weight = 300 }, null, SpaceMapping.Default, false);
            for (var role = TextRole.Strong; role <= TextRole.ListItem; role++)
                w.Slot((ushort)role, sheet[role], null, SpaceMapping.Default, false);
            w.End();

            Assert.That(_sink.Commands, Is.EqualTo(new[]
            {
                $"TEXT_STYLES 1 {Protocol.TextStyleSet.Clear} 0/{F.Weight}=i32(300) {Slot(TextRole.Strong)}/{F.Weight}=i32(700) "
                + $"{Slot(TextRole.H6)}/{F.Italic}=bool(1) {Slot(TextRole.ListItem)}/{F.Weight}=i32(500)",
            }));
        }
    }
}
