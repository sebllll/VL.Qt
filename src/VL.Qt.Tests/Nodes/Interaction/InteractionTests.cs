using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reactive;
using System.Reflection;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Core.Import;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using Rectangle = VL.Qt.Elements.Rectangle;

namespace VL.Qt.Tests.Nodes.Interaction
{
    using Interaction = VL.Qt.Elements.Interaction;
    /// <summary>
    /// Interaction chain: handler diff of the reconciler (create / unchanged / properties /
    /// remove / duplicates / element destroy / resync) and the Hover node (change detection, pull into channels).
    /// </summary>
    public class InteractionTests
    {
        private const string hover = nameof(Protocol.ElementType.HoverHandler);     // 32

        private RecordingSink _sink = null!;
        private IdAllocator _ids = null!;
        private OccurrenceRegistry _scene = null!;
        private InteractionRegistry _interactions = null!;
        private Reconciler _rec = null!;

        [SetUp]
        public void SetUp()
        {
            _sink = new RecordingSink();
            _ids = new IdAllocator();
            _scene = new OccurrenceRegistry();
            _interactions = new InteractionRegistry();
            _rec = new Reconciler(_sink, _ids, _scene, _interactions);
        }

        private static Group G(params Element[] children) => new() { Children = ImmutableArray.Create(children) };

        // Default bounds/fill: no element SETs, no element feedback: no element BIND (only the handler commands remain).
        private static Rectangle R(Interaction? interaction, float radius = 0) => new() { Interaction = interaction, Radius = radius };

        private static HoverInteraction H(ElementFeedback feedback, Interaction? previous = null)
            => new(previous, new FeedbackSlot(feedback, 0));

        private void Frame(Element? root)
        {
            _sink.Clear();
            _rec.Update(root, SpaceMapping.Default);
        }

        private string[] Commands => _sink.Commands.ToArray();

        [Test]
        public void NewChain_CreateSetReparentBind_AfterTheItem()
        {
            var a = new ElementFeedback();
            Frame(R(H(a)));

            Assert.That(Commands, Is.EqualTo(new[]
            {
                "CREATE 1 Rectangle", "REPARENT 1 0 0",
                $"CREATE 2 {hover}", "REPARENT 2 1 0", "BIND 2 1",
            }));
            Assert.That(_rec.Bindings[2], Is.EqualTo(new FeedbackSlot(a, 0)));
            Assert.That(_rec.FeedbackRouter.Count, Is.EqualTo(1));
            Assert.That(_interactions.ActiveHandlerOf(new FeedbackSlot(a, 0)), Is.Not.Null);
        }

        [Test]
        public void DefaultProperties_NotSent()
        {
            Frame(R(H(new ElementFeedback())));
            Assert.That(_sink.OfOp("SET"), Is.Empty, "Hover has no properties (no position)");
        }

        [Test]
        public void UnchangedFrame_NoOps_AlsoWhenOnlyTheElementChanges()
        {
            var chain = H(new ElementFeedback());
            var root = R(chain);
            Frame(root);
            Frame(root);
            Assert.That(Commands, Is.Empty, "reference-equal root");

            Frame(R(chain, radius: 0.1f));
            Assert.That(Commands, Is.EqualTo(new[] { $"SET 1 Radius f32(10)" }), "same chain instance -> no handler ops");
        }

        [Test]
        public void AddLink_CreatesOnlyTheNewHandler()
        {
            var a = new ElementFeedback();
            var b = new ElementFeedback();
            var first = H(a);
            Frame(R(first));

            Frame(R(H(b, first)));
            Assert.That(Commands, Is.EqualTo(new[] { $"CREATE 3 {hover}", "REPARENT 3 1 0", "BIND 3 2" }));
            Assert.That(_ids.Count, Is.EqualTo(3));
        }

        [Test]
        public void RemoveLink_DestroysHandler_FreesIdAndHandle_ResetsHover()
        {
            var a = new ElementFeedback();
            var b = new ElementFeedback();
            var first = H(a);
            Frame(R(H(b, first)));
            Assert.That(_ids.Count, Is.EqualTo(3));
            b[0].IsHovered = true;

            Frame(R(first));
            Assert.That(Commands, Is.EqualTo(new[] { "DESTROY 3" }));
            Assert.That(_ids.Count, Is.EqualTo(2));
            Assert.That(_rec.FeedbackRouter.Count, Is.EqualTo(1));
            Assert.That(_rec.Bindings.ContainsKey(3), Is.False);
            Assert.That(b.IsHovered(), Is.False, "released handle resets the slot");
            Assert.That(_interactions.ActiveHandlerOf(new FeedbackSlot(b, 0)), Is.Null);

            Frame(R(null));
            Assert.That(Commands, Is.EqualTo(new[] { "DESTROY 2" }));
            Assert.That(_interactions.Count, Is.Zero);
        }

        [Test]
        public void ChainOrder_DoesNotMatter()
        {
            var a = new ElementFeedback();
            var b = new ElementFeedback();
            Frame(R(H(b, H(a))));
            Frame(R(H(a, H(b))));
            Assert.That(Commands, Is.Empty);
        }

        [Test]
        public void Duplicate_AtTwoElements()
        {
            var a = new ElementFeedback();
            var chain = H(a);
            Frame(G(R(chain), R(chain, radius: 0.1f)));

            // Group 1, first rectangle 2 + its handler 3, second rectangle 4 without handler.
            Assert.That(_sink.OfOp("CREATE").ToArray(), Is.EqualTo(new[] { "CREATE 1 Group", "CREATE 2 Rectangle", $"CREATE 3 {hover}", "CREATE 4 Rectangle" }));
            Assert.That(Commands, Does.Contain("REPARENT 3 2 0"));
            Assert.That(a.Warning, Is.EqualTo(InteractionRegistry.InteractionPlaceholderWarning));
            Assert.That(_rec.FeedbackRouter.Count, Is.EqualTo(1));

            // The first element lets go: the second takes over one update later (reconciler invalidated).
            var second = R(chain, radius: 0.1f);
            Frame(G(R(null), second));
            Assert.That(Commands, Is.EqualTo(new[] { "DESTROY 3" }));
            Frame(G(R(null), second));
            Assert.That(Commands, Is.EqualTo(new[] { $"CREATE 3 {hover}", "REPARENT 3 4 0", "BIND 3 2" }));
            Assert.That(a.Warning, Is.Null, "warning cleared");

            Frame(G(R(null), second));
            Assert.That(Commands, Is.Empty);
        }

        [Test]
        public void Duplicate_InOneChain_OneHandler()
        {
            var a = new ElementFeedback();
            var slot = new FeedbackSlot(a, 0);
            var chain = new HoverInteraction(new HoverInteraction(null, slot), slot);
            Frame(R(chain));
            Assert.That(_sink.OfOp("CREATE").Count(), Is.EqualTo(2), "item + one handler");
            Assert.That(a.Warning, Is.EqualTo(InteractionRegistry.InteractionPlaceholderWarning));

            Frame(R(H(a)));
            Assert.That(Commands, Is.Empty, "the remaining link keeps the handler");
            Assert.That(a.Warning, Is.Null);
        }

        [Test]
        public void Duplicate_AcrossRenderers_FirstKeeps()
        {
            var otherSink = new RecordingSink();
            var other = new Reconciler(otherSink, new IdAllocator(), _scene, _interactions);
            var a = new ElementFeedback();
            var chain = H(a);
            Frame(R(chain));
            other.Update(R(chain, radius: 0.1f), SpaceMapping.Default);
            Assert.That(otherSink.OfOp("CREATE").ToArray(), Is.EqualTo(new[] { "CREATE 1 Rectangle" }));
            Assert.That(a.Warning, Is.EqualTo(InteractionRegistry.InteractionPlaceholderWarning));

            Frame(null);
            otherSink.Clear();
            other.Update(R(chain, radius: 0.1f), SpaceMapping.Default);
            Assert.That(otherSink.OfOp("CREATE").ToArray(), Is.EqualTo(new[] { $"CREATE 2 {hover}" }), "takes over after the owner is gone");
            Assert.That(a.Warning, Is.Null);
        }

        [Test]
        public void ElementDestroy_FreesHandlerIds_NoHandlerDestroy()
        {
            var a = new ElementFeedback();
            Frame(G(R(H(a)), R(null)));
            Assert.That(_ids.Count, Is.EqualTo(4));
            a[0].IsHovered = true;

            Frame(G(R(null)));
            Assert.That(Commands.Where(c => c.StartsWith("DESTROY")).ToArray(), Is.EqualTo(new[] { "DESTROY 3", "DESTROY 4" }),
                "handler of the first element by the chain diff, second element by the child diff");

            Frame(null);
            Assert.That(Commands, Is.EqualTo(new[] { "DESTROY 1" }));
            Assert.That(_ids.Count, Is.Zero);
            Assert.That(_rec.FeedbackRouter.Count, Is.Zero);
            Assert.That(_interactions.Count, Is.Zero);
            Assert.That(a.IsHovered(), Is.False);
        }

        [Test]
        public void ElementDestroy_WithHandler_OnlyItemDestroyed()
        {
            var a = new ElementFeedback();
            Frame(G(R(null), R(H(a))));
            Assert.That(_ids.Count, Is.EqualTo(4));

            Frame(G(R(null)));
            Assert.That(Commands, Is.EqualTo(new[] { "DESTROY 3" }), "QtNative removes the handler with its item");
            Assert.That(_ids.Count, Is.EqualTo(2));
            Assert.That(_rec.FeedbackRouter.Count, Is.Zero);
            Assert.That(_interactions.Count, Is.Zero);
        }

        [Test]
        public void Resync_ReplaysHandlers()
        {
            var a = new ElementFeedback();
            var root = R(H(a));
            Frame(root);
            var first = Commands;

            _rec.Discard();
            Assert.That(_interactions.Count, Is.Zero);
            Assert.That(_rec.FeedbackRouter.Count, Is.Zero);
            Frame(root);
            Assert.That(Commands.Select(c => c.Replace("BIND 2 2", "BIND 2 1")), Is.EqualTo(first), "same commands, new feedback handle");
        }

        [Test]
        public void HandlerTypeChange_DestroyAndCreate()
        {
            var a = new ElementFeedback();
            Frame(R(H(a)));
            Frame(R(new FakeInteraction(null, new FeedbackSlot(a, 0))));
            var c = Commands;
            Assert.That(c.Length, Is.EqualTo(4), string.Join(" | ", c));
            Assert.That(c[0], Is.EqualTo("DESTROY 2"));
            Assert.That(c[1], Does.StartWith("CREATE ").And.EndWith(" 99"));
            Assert.That(c[2], Does.EndWith(" 1 0").And.StartWith("REPARENT "));
            Assert.That(c[3], Does.EndWith(" 2").And.StartWith("BIND "));
        }

        // --- Interaction pin at every element node (pkg 03) ---

        // The system dialogs (Qt.Widgets.Dialogs) have no Interaction pin: their item has no size and no hit area.
        private static IEnumerable<Type> ElementNodeTypes() => typeof(RectangleNode).Assembly.GetTypes()
            .Where(t => t.IsPublic && t.Name.EndsWith("Node", StringComparison.Ordinal)
                && t.GetMethod("Update") is { } m && m.ReturnType == typeof(IElement)
                && t.GetCustomAttribute<ProcessNodeAttribute>()?.Category != Categories.WidgetDialogs);

        [Test]
        public void ElementNodes_AllHaveInteractionPin_NoIsHoveredPins()
        {
            var types = ElementNodeTypes().ToList();
            Assert.That(types.Select(t => t.Name), Is.SupersetOf(new[]
            {
                "TextNode", "ImageNode", "GroupNode", "GroupSpectralNode", "RowNode", "RowSpectralNode", "ColumnNode",
                "ColumnSpectralNode", "VideoNode", "ButtonNode", "RectangleNode",
            }));
            foreach (var t in types)
            {
                var names = t.GetMethod("Update")!.GetParameters().Select(p => p.Name).ToList();
                Assert.That(names, Does.Contain("interaction"), t.Name);
                Assert.That(names, Does.Not.Contain("isHovered").And.Not.Contain("isPressed").And.Not.Contain("pointerPosition"), t.Name);
                Assert.That(names.Contains("onClick"), Is.EqualTo(t == typeof(ButtonNode) || t == typeof(RoundButtonNode) || t == typeof(ToolButtonNode) || t == typeof(ItemDelegateNode)),
                    t.Name + ": On Click only at the Button, RoundButton, ToolButton and ItemDelegate");
                Assert.That(names.Contains("onActivated"), Is.EqualTo(t == typeof(DelayButtonNode)), t.Name + ": On Activated only at the DelayButton");
            }
        }

        [Test]
        public void ElementNodes_ChainReachesTheDescription_AndCreatesHandler()
        {
            var chain = new HoverNode(new RecordingMessages().Errors).Update(null, null);
            // The Shader node takes a resource client first (null: no shader resources).
            static object?[] ctorArgs(Type t) => t == typeof(ShaderNode) ? [null, new RecordingMessages().Errors] : [new RecordingMessages().Errors];
            foreach (var t in ElementNodeTypes())
            {
                using var node = (IDisposable)Activator.CreateInstance(t, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public,
                    null, ctorArgs(t), null)!;
                var method = t.GetMethod("Update")!;
                var ps = method.GetParameters();
                var args = new object?[ps.Length];
                for (int i = 0; i < ps.Length; i++)
                {
                    var pt = ps[i].ParameterType;
                    if (ps[i].Name == "interaction") args[i] = chain;
                    else if (pt.IsByRef) args[i] = null;
                    else if (pt == typeof(string)) args[i] = "";
                    else if (pt.IsGenericType && pt.GetGenericTypeDefinition().Name.StartsWith("Spread", StringComparison.Ordinal))
                        args[i] = pt.GetProperty("Empty")?.GetValue(null) ?? pt.GetField("Empty")!.GetValue(null);
                    else if (pt.IsValueType) args[i] = Activator.CreateInstance(pt);
                }
                var element = (Element)method.Invoke(node, args)!;
                Assert.That(element.Interaction, Is.SameAs(chain), t.Name);

                var sink = new RecordingSink();
                var rec = new Reconciler(sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
                rec.Update(element, SpaceMapping.Default);
                Assert.That(sink.OfOp("CREATE").Count(c => c.EndsWith(" " + hover, StringComparison.Ordinal)), Is.EqualTo(1), t.Name + ": one HoverHandler");
                Assert.That(sink.OfOp("BIND").Count(), Is.GreaterThanOrEqualTo(1), t.Name);
            }
        }

        private sealed class FakeInteraction(Interaction? previous, FeedbackSlot feedback) : Interaction(99, previous, feedback);

        [Test]
        public void SteadyState_NoAllocation()
        {
            var hoverNode = new HoverNode(new RecordingMessages().Errors);
            var rect = new RectangleNode(new RecordingMessages().Errors);
            var hovered = Channel.Create(false);
            var writer = new CommandWriter();
            var rec = new Reconciler(writer, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());

            void Run()
            {
                var chain = hoverNode.Update(null, hovered);
                var e = rect.Update(new Vector2(1, 1), Matrix.Identity, RectangleAnchor.Center, Color4.White, 0, Color4.Black, 0, 1, false, false, chain, null, true, out _, out _);
                writer.Clear();
                rec.Update((Element)e, SpaceMapping.Default);
                writer.EndFrame();
            }

            Run();
            Assert.That(rec.FeedbackRouter.Count, Is.EqualTo(2), "element and handler bound");
            for (int i = 0; i < 100; i++) Run();
            long allocated = Allocations.Fewest(Run);
            Assert.That(allocated, Is.EqualTo(0), "Hover + Rectangle + reconciler unchanged must not allocate");
            hoverNode.Dispose();
            rect.Dispose();
        }

        // --- Hover node ---

        [Test]
        public void HoverNode_ChangeDetection()
        {
            using var node = new HoverNode(new RecordingMessages().Errors);
            var a = node.Update(null, null);
            Assert.That(node.Update(null, null), Is.SameAs(a), "unchanged -> same instance");
            Assert.That(a, Is.InstanceOf<HoverInteraction>());
            Assert.That(a.Feedback, Is.EqualTo(node.Core.Slot));
            Assert.That(node.Update(null, Channel.Create(false)), Is.SameAs(a), "a channel does not change the handler");

            var previous = new HoverNode(new RecordingMessages().Errors).Update(null, null);
            var c = node.Update(previous, null);
            Assert.That(c, Is.Not.SameAs(a));
            Assert.That(c.Previous, Is.SameAs(previous), "chained");
        }

        [Test]
        public void HoverNode_PullsIntoChannels_OnChange_AuthorQt()
        {
            using var node = new HoverNode(new RecordingMessages().Errors);
            var hovered = Channel.Create(false);
            int writes = 0;
            using var sub = hovered.Subscribe(_ => writes++);
            writes = 0;

            node.Update(null, hovered);
            Assert.That(writes, Is.Zero, "unchanged -> no write");

            var s = node.Core.Feedback[0];
            s.IsHovered = true;
            node.Update(null, hovered);
            Assert.That(hovered.Value, Is.True);
            Assert.That(hovered.LatestAuthor, Is.EqualTo("Qt"));

            node.Update(null, hovered);
            Assert.That(writes, Is.EqualTo(1), "no second write");
        }

        [Test]
        public void HoverNode_ShowsDuplicateWarning()
        {
            var m = new RecordingMessages();
            using var node = new HoverNode(m.Errors);
            var chain = node.Update(null, null);
            Frame(G(R(chain), R(chain, radius: 0.1f)));
            node.Update(null, null);
            Assert.That(m.Shown, Is.EqualTo(InteractionRegistry.InteractionPlaceholderWarning));
            Assert.That(node.Core.Warning, Is.Not.Null);
        }

        [Test]
        public void RectangleNode_InteractionPin_ChangeByReference()
        {
            using var rect = new RectangleNode(new RecordingMessages().Errors);
            using var hoverNode = new HoverNode(new RecordingMessages().Errors);
            Element Run(Interaction? i) => (Element)rect.Update(new Vector2(1, 1), Matrix.Identity, RectangleAnchor.Center, Color4.White, 0,
                Color4.Black, 0, 1, false, false, i, null, true, out _, out _);

            var chain = hoverNode.Update(null, null);
            var e1 = Run(chain);
            Assert.That(e1.Interaction, Is.SameAs(chain));
            Assert.That(Run(chain), Is.SameAs(e1));
            Assert.That(Run(null).Interaction, Is.Null);
        }

        // --- Click, Point, Wheel nodes (pkg 05) ---

        private const string tap = nameof(Protocol.ElementType.TapHandler);       // 33
        private const string point = nameof(Protocol.ElementType.PointHandler);   // 34
        private const string wheel = nameof(Protocol.ElementType.WheelHandler);   // 35
        private const string acceptedButtons = nameof(Protocol.PropertyId.AcceptedButtons); // 769
        private const string acceptedDevices = nameof(Protocol.PropertyId.AcceptedDevices); // 770

        private static ClickInteraction C(ElementFeedback feedback, Interaction? previous = null, PointerButtons buttons = PointerButtons.Left, PointerDevices devices = PointerDevices.All)
            => new(previous, new FeedbackSlot(feedback, 0), buttons, devices);

        [Test]
        public void ClickPointWheel_DefaultProperties_NotSent()
        {
            var a = new ElementFeedback();
            Frame(R(new WheelInteraction(new PointInteraction(C(a), new FeedbackSlot(a, 0), PointerButtons.Left, PointerDevices.All),
                new FeedbackSlot(new ElementFeedback(), 0), PointerDevices.All)));
            Assert.That(_sink.OfOp("SET"), Is.Empty, "Left / All = QtNative defaults");
        }

        [Test]
        public void Chain_HoverClickPoint_ThreeHandlers()
        {
            var h = new ElementFeedback();
            var c = new ElementFeedback();
            var p = new ElementFeedback();
            var chain = new PointInteraction(C(c, H(h)), new FeedbackSlot(p, 0), PointerButtons.Left, PointerDevices.All);
            Frame(R(chain));
            Assert.That(_sink.OfOp("CREATE").ToArray(), Is.EqualTo(new[] { "CREATE 1 Rectangle", $"CREATE 2 {hover}", $"CREATE 3 {tap}", $"CREATE 4 {point}" }));
            Assert.That(_sink.OfOp("BIND").Count(), Is.EqualTo(3));
            Assert.That(_rec.FeedbackRouter.Count, Is.EqualTo(3));
        }

        [Test]
        public void ClickProperties_OnlySetWhenDifferent()
        {
            var a = new ElementFeedback();
            Frame(R(C(a, buttons: PointerButtons.Right | PointerButtons.Middle, devices: PointerDevices.TouchScreen)));
            Assert.That(_sink.OfOp("SET").ToArray(), Is.EqualTo(new[] { $"SET 2 {acceptedButtons} i32(6)", $"SET 2 {acceptedDevices} i32(2)" }));

            Frame(R(C(a, buttons: PointerButtons.Right | PointerButtons.Middle, devices: PointerDevices.All)));
            Assert.That(Commands, Is.EqualTo(new[] { $"SET 2 {acceptedDevices} i32(2147483647)" }), "All = Qt's AllDevices");

            Frame(R(C(a, buttons: PointerButtons.None, devices: PointerDevices.Mouse | PointerDevices.Pen)));
            Assert.That(Commands, Is.EqualTo(new[] { $"SET 2 {acceptedButtons} i32(0)", $"SET 2 {acceptedDevices} i32({0x1 | 0x8 | 0x10 | 0x20})" }));
        }

        [Test]
        public void WheelProperties_DevicesOnly()
        {
            var a = new ElementFeedback();
            Frame(R(new WheelInteraction(null, new FeedbackSlot(a, 0), PointerDevices.Mouse)));
            Assert.That(_sink.OfOp("SET").ToArray(), Is.EqualTo(new[] { $"SET 2 {acceptedDevices} i32(1)" }));
        }

        [Test]
        public void ClickNode_ChangeDetection()
        {
            using var node = new ClickNode(new RecordingMessages().Errors);
            var a = node.Update(null, null, null, null, null, PointerButtons.Left, PointerDevices.All);
            Assert.That(node.Update(null, null, null, null, null, PointerButtons.Left, PointerDevices.All), Is.SameAs(a));
            Assert.That(a.HandlerType, Is.EqualTo(Protocol.ElementType.TapHandler));
            var b = node.Update(null, null, null, null, null, PointerButtons.Right, PointerDevices.All);
            Assert.That(b, Is.Not.SameAs(a));
            Assert.That(((ClickInteraction)b).Buttons, Is.EqualTo(PointerButtons.Right));
            var c = node.Update(null, null, null, null, null, PointerButtons.Right, PointerDevices.Mouse);
            Assert.That(c, Is.Not.SameAs(b));
        }

        [Test]
        public void ClickNode_PullsEventsOnceAndStatesOnChange()
        {
            using var node = new ClickNode(new RecordingMessages().Errors);
            var pressed = Channel.Create(false);
            var clicked = Channel.Create(Unit.Default);
            var tapCount = Channel.Create(0);
            var longPressed = Channel.Create(Unit.Default);
            int clicks = 0, longs = 0, taps = 0, presses = 0;
            using var s1 = clicked.Subscribe(_ => clicks++);
            using var s2 = longPressed.Subscribe(_ => longs++);
            using var s3 = tapCount.Subscribe(_ => taps++);
            using var s4 = pressed.Subscribe(_ => presses++);
            clicks = longs = taps = presses = 0;

            void Update() => node.Update(null, pressed, clicked, tapCount, longPressed, PointerButtons.Left, PointerDevices.All);
            Update();
            Assert.That(clicks + longs + taps + presses, Is.Zero, "nothing happened -> nothing written");

            var s = node.Core.Feedback[0];
            s.IsPressed = true;
            s.PendingClicks = 2;
            s.PendingLongPresses = 1;
            s.TapCount = 2;
            Update();
            Assert.That(pressed.Value, Is.True);
            Assert.That(pressed.LatestAuthor, Is.EqualTo("Qt"));
            Assert.That(tapCount.Value, Is.EqualTo(2));
            Assert.That((clicks, longs, taps, presses), Is.EqualTo((2, 1, 1, 1)), "one value per click / long press");
            Assert.That(clicked.LatestAuthor, Is.EqualTo("Qt"));

            Update();
            Assert.That((clicks, longs, taps, presses), Is.EqualTo((2, 1, 1, 1)), "no second write");
        }

        [Test]
        public void ClickNode_Unconnected_DropsEvents_NoBacklog()
        {
            using var node = new ClickNode(new RecordingMessages().Errors);
            var s = node.Core.Feedback[0];
            s.PendingClicks = 5;
            s.PendingLongPresses = 3;
            node.Update(null, null, null, null, null, PointerButtons.Left, PointerDevices.All);
            Assert.That(s.PendingClicks, Is.Zero);
            Assert.That(s.PendingLongPresses, Is.Zero);

            var clicked = Channel.Create(Unit.Default);
            int clicks = 0;
            using var sub = clicked.Subscribe(_ => clicks++);
            clicks = 0;
            node.Update(null, null, clicked, null, null, PointerButtons.Left, PointerDevices.All);
            Assert.That(clicks, Is.Zero, "no flood of old clicks when connected later");
        }

        [Test]
        public void PointNode_ChangeDetection_AndPull()
        {
            using var node = new PointNode(new RecordingMessages().Errors);
            var a = node.Update(null, null, null, PointerButtons.Left, PointerDevices.All);
            Assert.That(node.Update(null, null, null, PointerButtons.Left, PointerDevices.All), Is.SameAs(a));
            Assert.That(node.Update(null, null, null, PointerButtons.Left, PointerDevices.TouchScreen), Is.Not.SameAs(a));

            var active = Channel.Create(false);
            var position = Channel.Create(Vector2.Zero);
            int writes = 0;
            using var s1 = active.Subscribe(_ => writes++);
            using var s2 = position.Subscribe(_ => writes++);
            writes = 0;
            node.Update(null, active, position, PointerButtons.Left, PointerDevices.All);
            Assert.That(writes, Is.Zero);

            var s = node.Core.Feedback[0];
            s.IsActive = true;
            s.PointerPosition = new Vector2(0.25f, 0.5f);
            node.Update(null, active, position, PointerButtons.Left, PointerDevices.All);
            Assert.That(active.Value, Is.True);
            Assert.That(position.Value, Is.EqualTo(new Vector2(0.25f, 0.5f)));
            Assert.That(active.LatestAuthor, Is.EqualTo("Qt"));
            Assert.That(position.LatestAuthor, Is.EqualTo("Qt"));
            Assert.That(writes, Is.EqualTo(2));

            node.Update(null, active, position, PointerButtons.Left, PointerDevices.All);
            Assert.That(writes, Is.EqualTo(2));
            s.IsActive = false; // the position stays
            node.Update(null, active, position, PointerButtons.Left, PointerDevices.All);
            Assert.That(active.Value, Is.False);
            Assert.That(position.Value, Is.EqualTo(new Vector2(0.25f, 0.5f)));
            Assert.That(writes, Is.EqualTo(3));
        }

        [Test]
        public void WheelNode_OncePerFrame_ThenOnceZero()
        {
            using var node = new WheelNode(new RecordingMessages().Errors);
            var a = node.Update(null, null, null, PointerDevices.All);
            Assert.That(node.Update(null, null, null, PointerDevices.All), Is.SameAs(a));
            Assert.That(node.Update(null, null, null, PointerDevices.Mouse), Is.Not.SameAs(a));

            var delta = Channel.Create(Vector2.Zero);
            var values = new List<Vector2>();
            using var sub = delta.Subscribe(values.Add);
            values.Clear();
            var s = node.Core.Feedback[0];

            node.Update(null, delta, null, PointerDevices.All);
            Assert.That(values, Is.Empty, "no motion at rest: nothing written");

            s.PendingWheel = new Vector2(0, 1);
            node.Update(null, delta, null, PointerDevices.All);
            s.PendingWheel = new Vector2(0, 1);
            node.Update(null, delta, null, PointerDevices.All);
            Assert.That(values, Is.EqualTo(new[] { new Vector2(0, 1), new Vector2(0, 1) }), "equal values in a row are written every frame");
            Assert.That(delta.LatestAuthor, Is.EqualTo("Qt"));

            node.Update(null, delta, null, PointerDevices.All);
            node.Update(null, delta, null, PointerDevices.All);
            Assert.That(values.Skip(2).ToArray(), Is.EqualTo(new[] { Vector2.Zero }), "once (0, 0) after motion");
        }

        [Test]
        public void WheelNode_Unconnected_DropsMotion()
        {
            using var node = new WheelNode(new RecordingMessages().Errors);
            node.Core.Feedback[0].PendingWheel = new Vector2(1, 1);
            node.Update(null, null, null, PointerDevices.All);
            Assert.That(node.Core.Feedback[0].PendingWheel, Is.EqualTo(Vector2.Zero));
        }

        [Test]
        public void WheelNode_Value_AddsMotion_CanBeReset()
        {
            using var node = new WheelNode(new RecordingMessages().Errors);
            var value = Channel.Create(Vector2.Zero);
            int writes = 0;
            using var sub = value.Subscribe(_ => writes++);
            writes = 0;
            var s = node.Core.Feedback[0];

            node.Update(null, null, value, PointerDevices.All);
            Assert.That(writes, Is.Zero, "no motion: nothing written");

            s.PendingWheel = new Vector2(0, 1);
            node.Update(null, null, value, PointerDevices.All);
            s.PendingWheel = new Vector2(0.5f, 2);
            node.Update(null, null, value, PointerDevices.All);
            Assert.That(value.Value, Is.EqualTo(new Vector2(0.5f, 3)), "sums up the deltas");
            Assert.That(value.LatestAuthor, Is.EqualTo("Qt"));
            Assert.That(writes, Is.EqualTo(2));

            node.Update(null, null, value, PointerDevices.All);
            Assert.That(writes, Is.EqualTo(2), "no write without motion (also not the (0, 0) of Delta)");

            value.Value = new Vector2(10, -1); // set / reset from outside
            s.PendingWheel = new Vector2(0, 1);
            node.Update(null, null, value, PointerDevices.All);
            Assert.That(value.Value, Is.EqualTo(new Vector2(10, 0)), "adds to the value set from outside");
        }

        [Test]
        public void ClickNode_TapCount_KeepsLastValue_NoResetToZero()
        {
            using var node = new ClickNode(new RecordingMessages().Errors);
            var tapCount = Channel.Create(0);
            var values = new List<int>();
            using var sub = tapCount.Subscribe(values.Add);
            values.Clear();
            void Update() => node.Update(null, null, null, tapCount, null, PointerButtons.Left, PointerDevices.All);
            var s = node.Core.Feedback[0];

            s.TapCount = 2;
            Update();
            s.TapCount = 0; // released handle / new handler (FeedbackRouter resets the slot)
            Update();
            Update();
            Assert.That(tapCount.Value, Is.EqualTo(2), "0 is not written: the count of the last click stays");
            s.TapCount = 1;
            Update();
            Assert.That(values, Is.EqualTo(new[] { 2, 1 }));

            // A new node (e.g. re-created by vvvv) on the same channel starts at 0: writes nothing until its first tap.
            using var fresh = new ClickNode(new RecordingMessages().Errors);
            fresh.Update(null, null, null, tapCount, null, PointerButtons.Left, PointerDevices.All);
            Assert.That(tapCount.Value, Is.EqualTo(1));
        }

        // --- Touch Points and Pinch nodes (pkg 09) ---

        [Test]
        public void TouchPointsProperties_DefaultsNotSent_OnlyChangesSet()
        {
            var a = new ElementFeedback();
            Frame(R(new TouchPointsInteraction(null, new FeedbackSlot(a, 0), true, PointerDevices.All)));
            Assert.That(Commands.Where(c => c.StartsWith("CREATE")), Is.EqualTo(new[] { "CREATE 1 Rectangle", $"CREATE 2 TouchPointsHandler" }));
            Assert.That(_sink.OfOp("SET"), Is.Empty, "occlusion on / All = QtNative defaults");

            var chain = new TouchPointsInteraction(null, new FeedbackSlot(a, 0), false, TouchPointsNode_DefaultDevices);
            Frame(R(chain));
            Assert.That(Commands, Is.EqualTo(new[]
            {
                $"SET 2 Occlusion bool(0)",
                $"SET 2 {acceptedDevices} i32({0x2 | 0x8 | 0x10 | 0x20})",
            }));
        }

        private static readonly PointerDevices TouchPointsNode_DefaultDevices = PointerDevices.TouchScreen | PointerDevices.Pen;

        [Test]
        public void PinchProperties_DefaultsNotSent_OnlyChangesSet()
        {
            var a = new ElementFeedback();
            Frame(R(new PinchInteraction(null, new FeedbackSlot(a, 0), 2, 2, PointerDevices.All)));
            Assert.That(_sink.OfOp("CREATE").ToArray(), Is.EqualTo(new[] { "CREATE 1 Rectangle", $"CREATE 2 PinchHandler" }));
            Assert.That(_sink.OfOp("SET"), Is.Empty);

            Frame(R(new PinchInteraction(null, new FeedbackSlot(a, 0), 3, 4, PointerDevices.TouchScreen)));
            Assert.That(Commands, Is.EqualTo(new[]
            {
                $"SET 2 MinimumPointCount i32(3)",
                $"SET 2 MaximumPointCount i32(4)",
                $"SET 2 {acceptedDevices} i32(2)",
            }));
        }

        [Test]
        public void TouchPointsNode_DefaultsAndChangeDetection()
        {
            using var node = new TouchPointsNode(new RecordingMessages().Errors);
            var a = (TouchPointsInteraction)node.Update(null, null, PointerDevices.All, true);
            Assert.That(node.Update(null, null, PointerDevices.All, true), Is.SameAs(a));
            Assert.That(node.Update(null, null, PointerDevices.All, false), Is.Not.SameAs(a));
        }

        [Test]
        public void TouchPointsNode_WritesSpreadOnlyOnChange()
        {
            using var node = new TouchPointsNode(new RecordingMessages().Errors);
            var points = Channel.Create(Spread<VL.Qt.Elements.TouchPoint>.Empty);
            var writes = new List<Spread<VL.Qt.Elements.TouchPoint>?>();
            using var sub = points.Subscribe(writes.Add);
            writes.Clear();
            void Update() => node.Update(null, points, TouchPointsNode_DefaultDevices, true);

            Update();
            Assert.That(writes, Is.Empty, "no event yet: nothing written");

            var reg = new FeedbackRouter();
            uint h = reg.Acquire(node.Core.Slot);
            reg.Dispatch(new FeedbackRouterTests.Poll().TouchPoints(h, (1, 50, 0, 0.5f, 0, 0), (2, 100, 0, 0.5f, 0, 0)).Bytes);
            Update();
            Assert.That(writes, Has.Count.EqualTo(1));
            Assert.That(points.Value!.Select(p => p.Id), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(points.Value![1].Position, Is.EqualTo(new Vector2(1, 0)), "pixels -> units");
            Assert.That(points.LatestAuthor, Is.EqualTo("Qt"));

            for (int i = 0; i < 3; i++) Update();
            Assert.That(writes, Has.Count.EqualTo(1), "unchanged: no write");

            reg.Dispatch(new FeedbackRouterTests.Poll().TouchPoints(h).Bytes);
            Update();
            Assert.That(writes, Has.Count.EqualTo(2));
            Assert.That(points.Value, Is.Empty);
        }

        [Test]
        public void TouchPointsNode_SteadyState_NoAllocation()
        {
            using var node = new TouchPointsNode(new RecordingMessages().Errors);
            var points = Channel.Create(Spread<VL.Qt.Elements.TouchPoint>.Empty);
            var reg = new FeedbackRouter();
            uint h = reg.Acquire(node.Core.Slot);
            reg.Dispatch(new FeedbackRouterTests.Poll().TouchPoints(h, (1, 50, 0, 0.5f, 0, 0)).Bytes);
            for (int i = 0; i < 100; i++) node.Update(null, points, TouchPointsNode_DefaultDevices, true);
            Assert.That(Allocations.Fewest(() => node.Update(null, points, TouchPointsNode_DefaultDevices, true)), Is.EqualTo(0));
        }

        [Test]
        public void PinchNode_PullsValues_KeepsLastAfterTheEnd()
        {
            using var node = new PinchNode(new RecordingMessages().Errors);
            var active = Channel.Create(false);
            var scale = Channel.Create(1f);
            var rotation = Channel.Create(0f);
            var translation = Channel.Create(Vector2.Zero);
            var pivot = Channel.Create(Vector2.Zero);
            var scales = new List<float>();
            using var sub = scale.Subscribe(scales.Add);
            scales.Clear();
            void Update() => node.Update(null, active, scale, rotation, translation, pivot, 2, 2, PointerDevices.All);

            scale.Value = 3f; // set by the patch: not overwritten before a gesture
            Update();
            Assert.That(scale.Value, Is.EqualTo(3f));
            scales.Clear();

            var reg = new FeedbackRouter();
            uint h = reg.Acquire(node.Core.Slot);
            reg.Dispatch(new FeedbackRouterTests.Poll().Active(h, true).Pinch(h, 2f, 180, 10, 20, 300, 150).Bytes);
            Update();
            Assert.That(active.Value, Is.True);
            Assert.That(scale.Value, Is.EqualTo(2f));
            Assert.That(rotation.Value, Is.EqualTo(0.5f), "180 degrees = half a cycle");
            Assert.That(translation.Value, Is.EqualTo(new Vector2(0.1f, 0.2f)));
            Assert.That(pivot.Value, Is.EqualTo(new Vector2(3f, 1.5f)));
            Assert.That(scale.LatestAuthor, Is.EqualTo("Qt"));

            for (int i = 0; i < 3; i++) Update();
            Assert.That(scales, Has.Count.EqualTo(1), "only on change");

            reg.Dispatch(new FeedbackRouterTests.Poll().Active(h, false).Bytes);
            Update();
            Assert.That(active.Value, Is.False);
            Assert.That(scale.Value, Is.EqualTo(2f), "keeps the last value");
            Assert.That(rotation.Value, Is.EqualTo(0.5f));
        }

        [Test]
        public void PinchNode_InvalidPointCounts_ErrorAtTheNode_DefaultsSent()
        {
            var m = new RecordingMessages();
            using var node = new PinchNode(m.Errors);
            var a = (PinchInteraction)node.Update(null, null, null, null, null, null, 1, 2, PointerDevices.All);
            Assert.That(node.Core.InputError, Is.Not.Null);
            Assert.That((a.MinimumPointCount, a.MaximumPointCount), Is.EqualTo((2, 2)), "nothing invalid goes to QtNative");
            node.Update(null, null, null, null, null, null, 1, 2, PointerDevices.All);
            Assert.That(m.Shows, Is.EqualTo(1), "shown once");

            var b = (PinchInteraction)node.Update(null, null, null, null, null, null, 4, 3, PointerDevices.All);
            Assert.That(node.Core.InputError, Is.Not.Null, "minimum above maximum");
            Assert.That(b.MinimumPointCount, Is.EqualTo(2));

            var c = (PinchInteraction)node.Update(null, null, null, null, null, null, 2, 3, PointerDevices.All);
            Assert.That(node.Core.InputError, Is.Null);
            Assert.That(m.Shown, Is.Null, "removed");
            Assert.That((c.MinimumPointCount, c.MaximumPointCount), Is.EqualTo((2, 3)));
        }

        // --- Drag node (pkg 12) ---

        private const string drag = nameof(Protocol.ElementType.DragHandler); // 38

        private static DragInteraction D(ElementFeedback feedback, bool moves = true, DragAxis axis = DragAxis.Both, DragLimits? limits = null,
            PointerButtons buttons = PointerButtons.Left, PointerDevices devices = PointerDevices.All)
            => new(null, new FeedbackSlot(feedback, 0), moves, axis, limits ?? DragLimits.None, buttons, devices);

        private static Rectangle RB(Interaction? interaction, Matrix transform) => new() { Interaction = interaction, Transform = transform };

        [Test]
        public void DragProperties_DefaultsNotSent_OnlyChangesSet()
        {
            var a = new ElementFeedback();
            Frame(R(D(a)));
            Assert.That(_sink.OfOp("CREATE").ToArray(), Is.EqualTo(new[] { "CREATE 1 Rectangle", $"CREATE 2 {drag}" }));
            Assert.That(_sink.OfOp("SET"), Is.Empty, "moves on / both axes / no limits / Left / All = QtNative defaults");

            Frame(R(D(a, moves: false, axis: DragAxis.Vertical, limits: new DragLimits(-1, 0, 1, 0), buttons: PointerButtons.Right)));
            Assert.That(Commands, Is.EqualTo(new[]
            {
                $"SET 2 MovesElement bool(0)",
                $"SET 2 DragAxis i32(2)",
                $"SET 2 DragLimits rect(-100,0,100,0)",
                $"SET 2 {acceptedButtons} i32(2)",
            }));

            Frame(R(D(a, moves: false, axis: DragAxis.Vertical, limits: new DragLimits(float.NegativeInfinity, 0, 1, float.PositiveInfinity), buttons: PointerButtons.Right)));
            Assert.That(Commands, Is.EqualTo(new[] { $"SET 2 DragLimits rect(-Infinity,0,100,Infinity)" }));
        }

        [Test]
        public void DragNode_Pins_ToProperties_InUnits()
        {
            using var node = new DragNode(new RecordingMessages().Errors);
            var a = (DragInteraction)node.Update(null, null, null, true, DragAxis.Both, default, default, PointerButtons.Left, PointerDevices.All);
            Assert.That(a.MovesElement, Is.True);
            Assert.That(a.Limits, Is.EqualTo(DragLimits.None));
            Assert.That(node.Update(null, null, null, true, DragAxis.Both, default, default, PointerButtons.Left, PointerDevices.All), Is.SameAs(a));

            var b = (DragInteraction)node.Update(null, null, null, true, DragAxis.Horizontal, new Vector2(-1, 0), default, PointerButtons.Left, PointerDevices.All);
            Assert.That(b, Is.Not.SameAs(a));
            Assert.That(b.Axis, Is.EqualTo(DragAxis.Horizontal));
            Assert.That(b.Limits, Is.EqualTo(new DragLimits(-1, 0, float.PositiveInfinity, float.PositiveInfinity)), "units as given (the reconciler converts), missing max = +inf");
            Assert.That(node.Core.InputError, Is.Null);
        }

        [Test]
        public void DragNode_MinGreaterMax_ErrorAtTheNode_LimitsIgnored()
        {
            var m = new RecordingMessages();
            using var node = new DragNode(m.Errors);
            var a = (DragInteraction)node.Update(null, null, null, true, DragAxis.Both, new Vector2(1, 0), new Vector2(0, 0), PointerButtons.Left, PointerDevices.All);
            Assert.That(node.Core.InputError, Is.Not.Null);
            Assert.That(m.Shows, Is.EqualTo(1));
            Assert.That(a.Limits, Is.EqualTo(DragLimits.None), "nothing invalid goes to QtNative");

            node.Update(null, null, null, true, DragAxis.Both, new Vector2(1, 0), new Vector2(0, 0), PointerButtons.Left, PointerDevices.All);
            Assert.That(m.Shows, Is.EqualTo(1), "shown once");

            node.Update(null, null, null, true, DragAxis.Both, new Vector2(0, 0), new Vector2(1, 0), PointerButtons.Left, PointerDevices.All);
            Assert.That(node.Core.InputError, Is.Null);
            Assert.That(m.Shown, Is.Null, "removed");
        }

        [Test]
        public void DragNode_PullsDraggingAndDelta_EveryDragUpdate()
        {
            using var node = new DragNode(new RecordingMessages().Errors);
            var dragging = Channel.Create(false);
            var delta = Channel.Create(Vector2.Zero);
            var deltas = new List<Vector2>();
            using var sub = delta.Subscribe(deltas.Add);
            deltas.Clear();
            void Update() => node.Update(null, dragging, delta, true, DragAxis.Both, default, default, PointerButtons.Left, PointerDevices.All);

            Update();
            Assert.That(deltas, Is.Empty, "no drag yet: nothing written");

            var reg = new FeedbackRouter();
            uint h = reg.Acquire(node.Core.Slot);
            reg.Dispatch(new FeedbackRouterTests.Poll().Active(h, true).Drag(h, 50, 0).Bytes);
            Update();
            Assert.That(dragging.Value, Is.True);
            Assert.That(dragging.LatestAuthor, Is.EqualTo("Qt"));
            Assert.That(delta.Value, Is.EqualTo(new Vector2(0.5f, 0)), "pixels -> units");
            Assert.That(delta.LatestAuthor, Is.EqualTo("Qt"));

            reg.Dispatch(new FeedbackRouterTests.Poll().Active(h, false).Bytes);
            Update();
            Update();
            Assert.That(dragging.Value, Is.False);
            Assert.That(delta.Value, Is.EqualTo(new Vector2(0.5f, 0)), "keeps the last drag's value");

            // A new drag with the same movement is still reported (QtNative sends it once per drag).
            reg.Dispatch(new FeedbackRouterTests.Poll().Active(h, true).Drag(h, 50, 0).Bytes);
            Update();
            Assert.That(deltas, Is.EqualTo(new[] { new Vector2(0.5f, 0), new Vector2(0.5f, 0) }));
        }

        [Test]
        public void DragNode_ConnectedDelta_KeepsItsValueUntilTheFirstDrag()
        {
            using var node = new DragNode(new RecordingMessages().Errors);
            var delta = Channel.Create(new Vector2(0.3f, 0));
            void Update(IChannel<Vector2>? d) => node.Update(null, null, d, true, DragAxis.Both, default, default, PointerButtons.Left, PointerDevices.All);

            Update(delta);
            Update(delta);
            Assert.That(delta.Value, Is.EqualTo(new Vector2(0.3f, 0)), "an untouched feedback does not overwrite a fresh value");

            var reg = new FeedbackRouter();
            uint h = reg.Acquire(node.Core.Slot);
            reg.Dispatch(new FeedbackRouterTests.Poll().Active(h, true).Drag(h, 50, 0).Bytes);
            Update(delta);
            Assert.That(delta.Value, Is.EqualTo(new Vector2(0.5f, 0)));
            Assert.That(delta.LatestAuthor, Is.EqualTo("Qt"));

            // A channel connected after a drag gets the drag's value, as with Pinch and Touch Points.
            var late = Channel.Create(new Vector2(0.3f, 0));
            Update(late);
            Assert.That(late.Value, Is.EqualTo(new Vector2(0.5f, 0)));
        }

        [Test]
        public void FeedbackChannels_TakeUpdate_Rules()
        {
            var channel = Channel.Create(1f);
            IChannel<float>? last = null;
            int lastUpdates = 0;
            Assert.That(FeedbackChannels.TakeUpdate(channel, ref last, ref lastUpdates, 0), Is.False, "connected before any update");
            Assert.That(FeedbackChannels.TakeUpdate(channel, ref last, ref lastUpdates, 0), Is.False);
            Assert.That(FeedbackChannels.TakeUpdate(channel, ref last, ref lastUpdates, 1), Is.True, "updated");
            Assert.That(FeedbackChannels.TakeUpdate(channel, ref last, ref lastUpdates, 1), Is.False, "at rest");
            Assert.That(FeedbackChannels.TakeUpdate(null, ref last, ref lastUpdates, 2), Is.False, "unconnected");
            Assert.That(last, Is.Null);
            Assert.That(FeedbackChannels.TakeUpdate(channel, ref last, ref lastUpdates, 2), Is.True, "reconnected after an update");
        }

        [Test]
        public void FeedbackChannels_WriteState_OnChangeOrNewChannel_ForgetsUnconnected()
        {
            var channel = Channel.Create(false);
            int writes = 0;
            using var sub = channel.Subscribe(_ => writes++);
            writes = 0;
            IChannel<bool>? last = null;
            bool lastValue = false;
            FeedbackChannels.WriteState(channel, ref last, ref lastValue, true);
            FeedbackChannels.WriteState(channel, ref last, ref lastValue, true);
            Assert.That(writes, Is.EqualTo(1));
            Assert.That(channel.LatestAuthor, Is.EqualTo("Qt"));
            FeedbackChannels.WriteState(null, ref last, ref lastValue, true);
            Assert.That(last, Is.Null);
            FeedbackChannels.WriteState(channel, ref last, ref lastValue, true);
            Assert.That(writes, Is.EqualTo(1), "EnsureValue: the value is the same");
        }

        [Test]
        public void Drag_UnchangedTransformPin_SendsNoTransform_ChangedSends()
        {
            // QtNative resets the drag offset on every SET TRANSFORM: only a changed Transform pin may send it.
            var a = new ElementFeedback();
            var chain = D(a);
            var transform = Matrix.Translation(0, 0, 0) * Matrix.Scaling(2);
            Frame(RB(chain, transform));
            Assert.That(Commands.Count(c => c.StartsWith($"SET 1 Transform ")), Is.EqualTo(1));

            for (int i = 0; i < 3; i++)
            {
                Frame(RB(chain, transform)); // new description, same value
                Assert.That(Commands, Is.Empty, "unchanged Transform: no TRANSFORM, no reset of the drag offset");
            }

            // Animated Transform pin: every changed value is sent, so it overrules the drag each frame.
            Frame(RB(chain, Matrix.Translation(0.1f, 0, 0)));
            Assert.That(Commands.Count(c => c.StartsWith($"SET 1 Transform ")), Is.EqualTo(1));
            Frame(RB(chain, Matrix.Translation(0.2f, 0, 0)));
            Assert.That(Commands.Count(c => c.StartsWith($"SET 1 Transform ")), Is.EqualTo(1));
        }

        [Test]
        public void SteadyState_ClickPointWheel_NoAllocation()
        {
            var click = new ClickNode(new RecordingMessages().Errors);
            var pointNode = new PointNode(new RecordingMessages().Errors);
            var wheelNode = new WheelNode(new RecordingMessages().Errors);
            var dragNode = new DragNode(new RecordingMessages().Errors);
            var dragging = Channel.Create(false);
            var dragDelta = Channel.Create(Vector2.Zero);
            var rect = new RectangleNode(new RecordingMessages().Errors);
            var pressed = Channel.Create(false);
            var clicked = Channel.Create(Unit.Default);
            var tapCount = Channel.Create(0);
            var position = Channel.Create(Vector2.Zero);
            var delta = Channel.Create(Vector2.Zero);
            var wheelValue = Channel.Create(Vector2.Zero);
            var writer = new CommandWriter();
            var rec = new Reconciler(writer, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());

            void Run()
            {
                var chain = click.Update(null, pressed, clicked, tapCount, null, PointerButtons.Left, PointerDevices.All);
                chain = pointNode.Update(chain, null, position, PointerButtons.Left, PointerDevices.All);
                chain = wheelNode.Update(chain, delta, wheelValue, PointerDevices.All);
                chain = dragNode.Update(chain, dragging, dragDelta, true, DragAxis.Horizontal, new Vector2(-1, 0), new Vector2(1, 0),
                    PointerButtons.Left, PointerDevices.All);
                var e = rect.Update(new Vector2(1, 1), Matrix.Identity, RectangleAnchor.Center, Color4.White, 0, Color4.Black, 0, 1, false, false, chain, null, true, out _, out _);
                writer.Clear();
                rec.Update((Element)e, SpaceMapping.Default);
                writer.EndFrame();
            }

            Run();
            Assert.That(rec.FeedbackRouter.Count, Is.EqualTo(5), "element + four handlers bound");
            for (int i = 0; i < 100; i++) Run();
            long allocated = Allocations.Fewest(Run);
            Assert.That(allocated, Is.EqualTo(0), "Click + Point + Wheel + Drag + Rectangle + reconciler unchanged must not allocate");
            click.Dispose();
            pointNode.Dispose();
            wheelNode.Dispose();
            dragNode.Dispose();
            rect.Dispose();
        }
    }
}
