using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Qt.Elements;
using VL.Qt.Styles;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Styles
{
    /// <summary>Styles: StateValues, merge rule, base style, writer diff.</summary>
    public class StyleTests
    {
        private static readonly Color4 red = new(1, 0, 0, 1);
        private static readonly Color4 green = new(0, 1, 0, 1);

        private static Style WithRadius(StateValues<float> r) => new() { Frame = new FrameStyle { Radius = r } };

        private static StateValues<float> V(StyleStates s, float v) => default(StateValues<float>).With(s, v);

        [Test]
        public void With_SetsOnlyGivenStates_AndGetFallsBackToNormal()
        {
            var v = V(StyleStates.Normal | StyleStates.Hovered, 3);
            Assert.That(v[StyleState.Hovered].Value, Is.EqualTo(3));
            Assert.That(v[StyleState.Pressed].HasValue, Is.False);
            Assert.That(v.Get(StyleState.Pressed, -1), Is.EqualTo(3));
            Assert.That(V(StyleStates.Hovered, 5).Get(StyleState.Pressed, -1), Is.EqualTo(-1));
            Assert.That(V(StyleStates.Hovered, 5).Get(StyleState.Hovered, -1), Is.EqualTo(5));
            Assert.That(default(StateValues<float>).IsEmpty, Is.True);
            Assert.That(V(StyleStates.All, 1).IsEmpty, Is.False);
        }

        [Test]
        public void StateValuesMerge_PerState_OverWins()
        {
            var under = V(StyleStates.Normal, 1).With(StyleStates.Hovered, 2);
            var over = V(StyleStates.Hovered, 9).With(StyleStates.Pressed, 7);
            var m = StateValues<float>.Merge(under, over);
            Assert.That(m.Normal.Value, Is.EqualTo(1));
            Assert.That(m.Hovered.Value, Is.EqualTo(9));
            Assert.That(m.Pressed.Value, Is.EqualTo(7));
            Assert.That(m.Disabled.HasValue, Is.False);
        }

        [Test]
        public void Merge_NullAndEmpty_ReturnSameInstance()
        {
            var a = WithRadius(V(StyleStates.All, 4));
            Assert.That(StyleMerge.Merge((Style?)null, (Style?)null), Is.SameAs(Style.Empty));
            Assert.That(StyleMerge.Merge(a, null), Is.SameAs(a));
            Assert.That(StyleMerge.Merge(null, a), Is.SameAs(a));
            Assert.That(StyleMerge.Merge(a, Style.Empty), Is.SameAs(a));
            Assert.That(StyleMerge.Merge(Style.Empty, a), Is.SameAs(a));
        }

        // Every field of every part, set alone: the merge must keep it and ToString must show it.
        private static readonly (string Name, System.Func<StateValues<float>, StateValues<Color4>, StateValues<string>, StateValues<int>, Style> Make)[] fieldCases =
        {
            ("Frame.Color", (f, c, t, i) => new Style { Frame = new FrameStyle { Color = c } }),
            ("Frame.BorderColor", (f, c, t, i) => new Style { Frame = new FrameStyle { BorderColor = c } }),
            ("Frame.Radius", (f, c, t, i) => new Style { Frame = new FrameStyle { Radius = f } }),
            ("Frame.BorderWidth", (f, c, t, i) => new Style { Frame = new FrameStyle { BorderWidth = f } }),
            ("Frame.PaddingX", (f, c, t, i) => new Style { Frame = new FrameStyle { PaddingX = f } }),
            ("Frame.PaddingY", (f, c, t, i) => new Style { Frame = new FrameStyle { PaddingY = f } }),
            ("Frame.MinWidth", (f, c, t, i) => new Style { Frame = new FrameStyle { MinWidth = f } }),
            ("Frame.MinHeight", (f, c, t, i) => new Style { Frame = new FrameStyle { MinHeight = f } }),
            ("Text.Color", (f, c, t, i) => new Style { Text = Txt(c, v => new TextStyle { Color = v }) }),
            ("Text.FontFamily", (f, c, t, i) => new Style { Text = Txt(t, v => new TextStyle { FontFamily = v }) }),
            ("Text.FontSize", (f, c, t, i) => new Style { Text = Txt(f, v => new TextStyle { FontSize = v }) }),
            ("Text.Weight", (f, c, t, i) => new Style { Text = Txt(i, v => new TextStyle { Weight = v }) }),
            ("Indicator.Color", (f, c, t, i) => new Style { Indicator = new IndicatorStyle { Color = c } }),
            ("Indicator.Size", (f, c, t, i) => new Style { Indicator = new IndicatorStyle { Size = f } }),
            ("Indicator.Radius", (f, c, t, i) => new Style { Indicator = new IndicatorStyle { Radius = f } }),
            ("Indicator.BorderWidth", (f, c, t, i) => new Style { Indicator = new IndicatorStyle { BorderWidth = f } }),
            ("Track.Color", (f, c, t, i) => new Style { Track = new TrackStyle { Color = c } }),
            ("Track.FillColor", (f, c, t, i) => new Style { Track = new TrackStyle { FillColor = c } }),
            ("Track.Thickness", (f, c, t, i) => new Style { Track = new TrackStyle { Thickness = f } }),
            ("Track.Radius", (f, c, t, i) => new Style { Track = new TrackStyle { Radius = f } }),
        };

        // Text part from one field: the value of each set state becomes the text style of that state.
        private static StateValues<TextStyle> Txt<T>(StateValues<T> v, System.Func<T, TextStyle> make)
        {
            static Optional<TextStyle> Map(Optional<T> o, System.Func<T, TextStyle> make) => o.HasValue ? new Optional<TextStyle>(make(o.Value)) : default;
            return new(Map(v.Normal, make), Map(v.Hovered, make), Map(v.Pressed, make), Map(v.Disabled, make), Map(v.Checked, make));
        }

        private static Style MakeField(int index, StyleStates states, bool second = false)
        {
            var n = second ? 2 : 1;
            return fieldCases[index].Make(
                V(states, n),
                default(StateValues<Color4>).With(states, second ? green : red),
                default(StateValues<string>).With(states, "font" + n),
                default(StateValues<int>).With(states, 400 * n));
        }

        public static System.Collections.Generic.IEnumerable<int> FieldIndexes() => Enumerable.Range(0, fieldCases.Length);

        [TestCaseSource(nameof(FieldIndexes))]
        public void Merge_EachFieldSetAloneOnOver_IsKept(int index)
        {
            // Both parts exist on both sides, with another field set under, so that the part merge really runs.
            var under = MakeField((index + 1) % fieldCases.Length, StyleStates.All);
            var over = MakeField(index, StyleStates.All, second: true);
            var merged = StyleMerge.Merge(under, over);
            Assert.That(merged.ToString(), Does.Contain(fieldCases[index].Name + "[All]"));
            Assert.That(merged.ToString(), Does.Contain(fieldCases[(index + 1) % fieldCases.Length].Name + "[All]"));

            // Same part and same field on both sides: over wins, nothing of under is left.
            var other = MakeField(index, StyleStates.All);
            var m2 = StyleMerge.Merge(other, over);
            Assert.That(m2, Is.EqualTo(over));
        }

        [Test]
        public void ToString_ListsSetEntries_AndNamesTheEmptyStyle()
        {
            Assert.That(Style.Empty.ToString(), Is.EqualTo("Style (empty)"));
            Assert.That(new Style { Frame = new FrameStyle() }.ToString(), Is.EqualTo("Style (empty)"));
            var s = new Style
            {
                Frame = new FrameStyle { Color = default(StateValues<Color4>).With(StyleStates.Normal | StyleStates.Hovered, red) },
                Text = default(StateValues<TextStyle>).With(StyleStates.All, new TextStyle { FontSize = 12 }),
            };
            Assert.That(s.ToString(), Is.EqualTo("Frame.Color[Normal,Hovered], Text.FontSize[All]"));
        }

        [Test]
        public void Merge_OverAddsNothing_ReturnsUnder()
        {
            var under = WithRadius(V(StyleStates.All, 4));
            var over = WithRadius(V(StyleStates.Normal, 4));
            Assert.That(StyleMerge.Merge(under, over), Is.SameAs(under));
        }

        [Test]
        public void Merge_SharesPartsSetByOnlyOneSide()
        {
            var under = WithRadius(V(StyleStates.Normal, 4));
            var over = new Style { Text = default(StateValues<TextStyle>).With(StyleStates.Normal, new TextStyle { Color = red }) };
            var m = StyleMerge.Merge(under, over);
            Assert.That(m, Is.Not.SameAs(under).And.Not.SameAs(over));
            Assert.That(m.Frame, Is.SameAs(under.Frame));
            Assert.That(m.Text, Is.EqualTo(over.Text));
        }

        [Test]
        public void Merge_PerStateRule_AcrossParts()
        {
            var under = new Style { Frame = new FrameStyle { Radius = V(StyleStates.Normal, 1).With(StyleStates.Hovered, 2) } };
            var over = new Style { Frame = new FrameStyle { Radius = V(StyleStates.Hovered, 5), PaddingX = V(StyleStates.Normal, 3) } };
            var m = StyleMerge.Merge(under, over);
            Assert.That(m.Frame!.Radius.Normal.Value, Is.EqualTo(1));
            Assert.That(m.Frame.Radius.Hovered.Value, Is.EqualTo(5));
            Assert.That(m.Frame.PaddingX.Normal.Value, Is.EqualTo(3));
        }

        [Test]
        public void Equality_IsDeep()
        {
            Assert.That(BaseStyleBuild(), Is.EqualTo(BaseStyleBuild()));
            Assert.That(BaseStyleBuild(), Is.Not.SameAs(BaseStyleBuild()));
            Assert.That(WithRadius(V(StyleStates.Normal, 1)), Is.Not.EqualTo(WithRadius(V(StyleStates.Normal, 2))));
        }

        private static Style BaseStyleBuild() => new()
        {
            Frame = new FrameStyle { Color = default(StateValues<Color4>).With(StyleStates.Normal, red), Radius = V(StyleStates.All, 2) },
            Text = default(StateValues<TextStyle>).With(StyleStates.Normal, new TextStyle { FontFamily = "x" }),
        };

        [Test]
        public void BaseStyle_Default_SendsSameAsBefore()
        {
            var sink = new RecordingSink();
            BaseStyle.Write(sink, 7);
            Assert.That(sink.Commands, Has.Count.EqualTo(2));
            var line = sink.Commands[0];
            Assert.That(line, Does.StartWith("STYLE 7 " + Protocol.StyleSet.Clear + " "));
            var entries = line.Split(' ').Skip(3).ToArray();
            // 17 colors + 11 sizes; the text part goes as TEXT_STYLES
            Assert.That(entries, Has.Length.EqualTo(28));
            Assert.That(entries, Does.Contain($"{Protocol.StyleField.FramePaddingX}/0=f32(8)"));
            Assert.That(entries, Does.Contain($"{Protocol.StyleField.IndicatorColor}/4=color(0.8784314,0.8784314,0.8784314,1)"));

            // One complete text style per state (Normal laid under the others): color, family, size, weight.
            var text = sink.Commands[1];
            Assert.That(text, Does.StartWith("TEXT_STYLES 7 " + Protocol.TextStyleSet.Clear + " "));
            var textEntries = text.Split(' ').Skip(3).ToArray();
            Assert.That(textEntries, Has.Length.EqualTo(20));
            Assert.That(textEntries, Does.Contain($"0/{Protocol.TextStyleField.Weight}=i32(400)"));
            Assert.That(textEntries, Does.Contain($"0/{Protocol.TextStyleField.FontFamily}=string()"));
            Assert.That(textEntries, Does.Contain($"3/{Protocol.TextStyleField.Weight}=i32(400)"));
            Assert.That(textEntries, Does.Contain($"4/{Protocol.TextStyleField.FontSize}=f32(13)"));
        }

        private static Style WithText(StateValues<TextStyle> t) => new() { Text = t };

        private static StateValues<TextStyle> T(StyleStates s, TextStyle t) => default(StateValues<TextStyle>).With(s, t);

        [Test]
        public void Writer_Text_OneSlotPerState_NormalLaidUnder()
        {
            var sink = new RecordingSink();
            var s = WithText(T(StyleStates.Normal, new TextStyle { FontSize = 20, Weight = 500 })
                .With(StyleStates.Hovered, new TextStyle { Weight = 700 }));
            Assert.That(StyleWriter.Write(sink, 1, s, null), Is.True);
            var size = Protocol.TextStyleField.FontSize;
            var weight = Protocol.TextStyleField.Weight;
            // DIP as given: no unit conversion for widget slots. (The first send also clears the SET_STYLE table.)
            Assert.That(sink.OfOp("TEXT_STYLES").Single(), Is.EqualTo($"TEXT_STYLES 1 {Protocol.TextStyleSet.Clear}"
                + $" 0/{size}=f32(20) 0/{weight}=i32(500) 1/{size}=f32(20) 1/{weight}=i32(700) 2/{size}=f32(20) 2/{weight}=i32(500)"
                + $" 3/{size}=f32(20) 3/{weight}=i32(500) 4/{size}=f32(20) 4/{weight}=i32(500)"));
        }

        [Test]
        public void Writer_Text_ChangedState_SendsOneSlot_ChangedNormal_SendsEveryState()
        {
            var sink = new RecordingSink();
            var normal = new TextStyle { FontSize = 20 };
            var last = WithText(T(StyleStates.Normal, normal).With(StyleStates.Hovered, new TextStyle { Weight = 700 }));
            var now = WithText(T(StyleStates.Normal, normal).With(StyleStates.Hovered, new TextStyle { Weight = 800 }));
            Assert.That(StyleWriter.Write(sink, 1, now, last), Is.True);
            Assert.That(sink.Commands.Single(), Is.EqualTo($"TEXT_STYLES 1 0 1/{Protocol.TextStyleField.Weight}=i32(800)"));

            sink.Clear();
            var bigger = WithText(T(StyleStates.Normal, new TextStyle { FontSize = 24 }).With(StyleStates.Hovered, now.Text.Hovered.Value));
            Assert.That(StyleWriter.Write(sink, 1, bigger, now), Is.True);
            Assert.That(sink.Commands.Single().Split(' ').Skip(3), Is.EqualTo(Enumerable.Range(0, 5).Select(s => $"{s}/{Protocol.TextStyleField.FontSize}=f32(24)")));

            // A state set back to unset: its fields fall back to Normal, the field Normal lacks becomes unset.
            sink.Clear();
            var plain = WithText(T(StyleStates.Normal, bigger.Text.Normal.Value));
            Assert.That(StyleWriter.Write(sink, 1, plain, bigger), Is.True);
            Assert.That(sink.Commands.Single(), Is.EqualTo($"TEXT_STYLES 1 0 1/{Protocol.TextStyleField.Weight}=unset"));
        }

        [Test]
        public void Writer_Text_FieldSetOnNormalThenUnset_SendsUnsetForEveryState()
        {
            var sink = new RecordingSink();
            var weight = Protocol.TextStyleField.Weight;
            var size = Protocol.TextStyleField.FontSize;
            var last = WithText(T(StyleStates.Normal, new TextStyle { FontSize = 20, Weight = 700 }));
            var now = WithText(T(StyleStates.Normal, new TextStyle { FontSize = 20 }));
            Assert.That(StyleWriter.Write(sink, 1, now, last), Is.True);
            // Normal has no Weight any more: every state resolves without it, so QtNative gets an UNSET per slot.
            Assert.That(sink.Commands.Single(), Is.EqualTo($"TEXT_STYLES 1 0 0/{weight}=unset 1/{weight}=unset 2/{weight}=unset"
                + $" 3/{weight}=unset 4/{weight}=unset"));

            // The whole text part gone: every field of every state is unset.
            sink.Clear();
            Assert.That(StyleWriter.Write(sink, 1, WithText(default), now), Is.True);
            Assert.That(sink.Commands.Single().Split(' ').Skip(3), Is.EqualTo(Enumerable.Range(0, 5).Select(s => $"{s}/{size}=unset")));

            // A state value removed while Normal sets the field: the state shows the Normal value again, not unset.
            sink.Clear();
            var withHover = WithText(T(StyleStates.Normal, new TextStyle { Weight = 400 }).With(StyleStates.Hovered, new TextStyle { Weight = 700 }));
            Assert.That(StyleWriter.Write(sink, 1, WithText(T(StyleStates.Normal, new TextStyle { Weight = 400 })), withHover), Is.True);
            Assert.That(sink.Commands.Single(), Is.EqualTo($"TEXT_STYLES 1 0 1/{weight}=i32(400)"));
        }

        [Test]
        public void Writer_First_SendsClearAndAllEntries_SameStyleNothing()
        {
            var sink = new RecordingSink();
            var s = WithRadius(V(StyleStates.Normal, 3).With(StyleStates.Hovered, 4));
            Assert.That(StyleWriter.Write(sink, 1, s, null), Is.True);
            Assert.That(sink.Commands.Single(), Is.EqualTo($"STYLE 1 {Protocol.StyleSet.Clear} {Protocol.StyleField.FrameRadius}/0=f32(3) {Protocol.StyleField.FrameRadius}/1=f32(4)"));

            sink.Clear();
            Assert.That(StyleWriter.Write(sink, 1, s, s), Is.False);
            var equal = WithRadius(V(StyleStates.Normal, 3).With(StyleStates.Hovered, 4));
            Assert.That(StyleWriter.Write(sink, 1, equal, s), Is.False);
            Assert.That(sink.Commands, Is.Empty);
        }

        [Test]
        public void Writer_Diff_SendsOnlyChangedEntries_WithoutClear()
        {
            var sink = new RecordingSink();
            var last = WithRadius(V(StyleStates.Normal, 3).With(StyleStates.Hovered, 4));
            var now = WithRadius(V(StyleStates.Normal, 3).With(StyleStates.Hovered, 6));
            Assert.That(StyleWriter.Write(sink, 1, now, last), Is.True);
            Assert.That(sink.Commands.Single(), Is.EqualTo($"STYLE 1 0 {Protocol.StyleField.FrameRadius}/1=f32(6)"));
        }

        [Test]
        public void Writer_Unset_SendsFullWithClear()
        {
            var sink = new RecordingSink();
            var last = WithRadius(V(StyleStates.Normal, 3).With(StyleStates.Hovered, 4));
            var now = WithRadius(V(StyleStates.Normal, 3));
            Assert.That(StyleWriter.Write(sink, 1, now, last), Is.True);
            Assert.That(sink.Commands.Single(), Is.EqualTo($"STYLE 1 {Protocol.StyleSet.Clear} {Protocol.StyleField.FrameRadius}/0=f32(3)"));
        }

        [Test]
        public void Writer_ReducedForm_AllStatesSendsOneEntry()
        {
            var sink = new RecordingSink();
            var s = new Style { Frame = new FrameStyle { Color = default(StateValues<Color4>).With(StyleStates.All, green) } };
            StyleWriter.Write(sink, 1, s, null);
            Assert.That(sink.Commands.Single().Split(' ').Skip(3).Count(), Is.EqualTo(1));
        }

        [Test]
        public void Writer_HoveredBecomesEqualToNormal_CountsAsRemoved()
        {
            var sink = new RecordingSink();
            var last = WithRadius(V(StyleStates.Normal, 3).With(StyleStates.Hovered, 4));
            var now = WithRadius(V(StyleStates.All, 3));
            Assert.That(StyleWriter.Write(sink, 1, now, last), Is.True);
            Assert.That(sink.Commands.Single(), Is.EqualTo($"STYLE 1 {Protocol.StyleSet.Clear} {Protocol.StyleField.FrameRadius}/0=f32(3)"));
        }

        [Test]
        public void Writer_DiffersOnlyInRedundantStates_WritesNothing()
        {
            var sink = new RecordingSink();
            var last = WithRadius(V(StyleStates.Normal, 3));
            var now = WithRadius(V(StyleStates.All, 3));
            Assert.That(StyleWriter.Write(sink, 1, now, last), Is.False);
            Assert.That(sink.Commands, Is.Empty);
        }
    }
}
