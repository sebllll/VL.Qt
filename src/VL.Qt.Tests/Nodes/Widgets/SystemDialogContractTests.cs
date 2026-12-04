using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using Path = VL.Lib.IO.Path;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>Values the five system dialogs share: type ids, wire numbers, pin defaults.</summary>
    public class SystemDialogContractTests
    {
        [Test]
        public void TypeIds_AreThoseOfTheProtocol()
        {
            Assert.That(new[] { ElementType.FileDialog, ElementType.FolderDialog, ElementType.ColorDialog, ElementType.FontDialog, ElementType.MessageDialog }
                .Select(t => (ushort)t), Is.EqualTo(new ushort[] { 63, 64, 65, 66, 67 }));
            Assert.That(new[] { Protocol.ElementType.FileDialog, Protocol.ElementType.FolderDialog, Protocol.ElementType.ColorDialog, Protocol.ElementType.FontDialog,
                Protocol.ElementType.MessageDialog }, Is.EqualTo(new ushort[] { 63, 64, 65, 66, 67 }));
            Assert.That(new Element[] { new FileDialog(), new FolderDialog(), new ColorDialog(), new FontDialog(), new MessageDialog() }.Select(e => e.Type),
                Is.EqualTo(new[] { ElementType.FileDialog, ElementType.FolderDialog, ElementType.ColorDialog, ElementType.FontDialog, ElementType.MessageDialog }));
        }

        [Test]
        public void PropertyAndEventIds_AreThoseOfTheProtocol()
        {
            Assert.That(new[] { Protocol.PropertyId.FileMode, Protocol.PropertyId.NameFilters, Protocol.PropertyId.CurrentFolder, Protocol.PropertyId.SelectedFile,
                Protocol.PropertyId.ShowAlpha, Protocol.PropertyId.InformativeText, Protocol.PropertyId.DetailedText },
                Is.EqualTo(new ushort[] { 746, 747, 748, 749, 750, 751, 752 }));
            Assert.That(Protocol.EventId.DialogSelection, Is.EqualTo((ushort)26));
            Assert.That(Protocol.AbiVersion, Is.GreaterThanOrEqualTo(45));
        }

        [Test]
        public void FileDialogMode_HasTheQtFileModeValues()
        {
            Assert.That(new[] { FileDialogMode.Open, FileDialogMode.OpenMultiple, FileDialogMode.Save }.Select(m => (int)m), Is.EqualTo(new[] { 0, 1, 2 }));
        }

        [TestCase(typeof(FileDialogNode), "fileMode", FileDialogMode.Open)]
        [TestCase(typeof(MessageDialogNode), "standardButtons", DialogButton.Ok)]
        public void EnumPinDefaults_AreReadableAndMatchTheElement(Type node, string pin, object expected)
        {
            var parameter = node.GetMethod("Update")!.GetParameters().Single(p => p.Name == pin);
            var attribute = parameter.GetCustomAttribute<System.ComponentModel.DefaultValueAttribute>();
            Assert.That(attribute?.Value, Is.Not.Null, "the string is readable by the enum's converter");
            Assert.That(PinReflection.DefaultOf(parameter), Is.EqualTo(expected));
            Assert.That(PinReflection.DefaultOf(parameter), Is.EqualTo(node == typeof(FileDialogNode) ? new FileDialog().FileMode : new MessageDialog().StandardButtons),
                "the pin and the element agree");
        }

        [Test]
        public void ColorPinDefault_IsOpaqueWhite_LikeTheElement()
        {
            var parameter = typeof(ColorDialogNode).GetMethod("Update")!.GetParameters().Single(p => p.Name == "color");
            var attribute = parameter.GetCustomAttribute<System.ComponentModel.DefaultValueAttribute>();
            Assert.That(attribute, Is.Not.Null);
            var c = ((string)attribute!.Value!).Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Assert.That(new Color4(c[0], c[1], c[2], c[3]), Is.EqualTo(Color4.White), "the string form vvvv reads");
            Assert.That(new ColorDialog().Color, Is.EqualTo(Color4.White));
        }

        /// <summary>
        /// The first frame creates the dialog, sends the style (a system dialog is a widget: the dialog Qt Quick draws follows it), ties it to
        /// parent and feedback, and sends no setting (QtNative defaults are the element's).
        /// </summary>
        internal static void AssertCreatedWithoutSets(string[] cmds, string type)
        {
            Assert.That(cmds.Where(c => !c.StartsWith("STYLE 1 ") && !c.StartsWith("TEXT_STYLES 1 ")),
                Is.EqualTo(new[] { $"CREATE 1 {type}", "REPARENT 1 0 0", "BIND 1 1" }));
            Assert.That(cmds.Count(c => c.StartsWith("STYLE 1 ")), Is.EqualTo(1), "the style of the dialog");
        }

        internal static IChannel<T> Connected<T>(T initial, out List<T> values)
        {
            var channel = Channel.Create(initial);
            var list = new List<T>();
            channel.Subscribe(v => list.Add(v!));
            list.Clear();
            values = list;
            return channel;
        }
    }
}
