using NUnit.Framework;
using VL.Lib.IO;

namespace VL.Qt.Tests.Scene
{
    /// <summary>InputMapping: vvvv Keys / MouseButtons to Qt values.</summary>
    public class InputMappingTests
    {
        [Test]
        public void Buttons_MapEachFlag()
        {
            Assert.That(InputMapping.ToQtButtons(MouseButtons.None), Is.EqualTo(0));
            Assert.That(InputMapping.ToQtButtons(MouseButtons.Left), Is.EqualTo(1));
            Assert.That(InputMapping.ToQtButtons(MouseButtons.Right), Is.EqualTo(2));
            Assert.That(InputMapping.ToQtButtons(MouseButtons.Middle), Is.EqualTo(4));
            Assert.That(InputMapping.ToQtButtons(MouseButtons.XButton1), Is.EqualTo(8));
            Assert.That(InputMapping.ToQtButtons(MouseButtons.XButton2), Is.EqualTo(0x10));
            Assert.That(InputMapping.ToQtButtons(MouseButtons.Left | MouseButtons.Right), Is.EqualTo(3));
        }

        [Test]
        public void Modifiers_MapShiftControlAlt()
        {
            Assert.That(InputMapping.ToQtModifiers(Keys.None), Is.EqualTo(0));
            Assert.That(InputMapping.ToQtModifiers(Keys.Shift), Is.EqualTo(0x02000000));
            Assert.That(InputMapping.ToQtModifiers(Keys.Control), Is.EqualTo(0x04000000));
            Assert.That(InputMapping.ToQtModifiers(Keys.Alt), Is.EqualTo(0x08000000));
            Assert.That(InputMapping.ToQtModifiers(Keys.Control | Keys.Shift), Is.EqualTo(0x06000000));
            // The key code part is not a modifier.
            Assert.That(InputMapping.ToQtModifiers(Keys.A), Is.EqualTo(0));
        }

        [TestCase(Keys.A, 0x41)]
        [TestCase(Keys.Z, 0x5a)]
        [TestCase(Keys.D0, 0x30)]
        [TestCase(Keys.D9, 0x39)]
        [TestCase(Keys.NumPad0, 0x30)]
        [TestCase(Keys.NumPad9, 0x39)]
        [TestCase(Keys.F1, 0x01000030)]
        [TestCase(Keys.F12, 0x0100003b)]
        [TestCase(Keys.F24, 0x01000047)]
        [TestCase(Keys.Escape, 0x01000000)]
        [TestCase(Keys.Tab, 0x01000001)]
        [TestCase(Keys.Back, 0x01000003)]
        [TestCase(Keys.Return, 0x01000004)]
        [TestCase(Keys.Delete, 0x01000007)]
        [TestCase(Keys.Left, 0x01000012)]
        [TestCase(Keys.Down, 0x01000015)]
        [TestCase(Keys.PageDown, 0x01000017)]
        [TestCase(Keys.ShiftKey, 0x01000020)]
        [TestCase(Keys.LControlKey, 0x01000021)]
        [TestCase(Keys.Menu, 0x01000023)]
        [TestCase(Keys.Space, 0x20)]
        [TestCase(Keys.Add, 0x2b)]
        [TestCase(Keys.OemMinus, 0x2d)]
        public void Key_Maps(Keys key, int qt)
            => Assert.That(InputMapping.ToQtKey(key), Is.EqualTo(qt));

        [Test]
        public void Key_IgnoresModifierBits()
            => Assert.That(InputMapping.ToQtKey(Keys.A | Keys.Control | Keys.Shift), Is.EqualTo(0x41));

        [Test]
        public void Key_UnknownGivesQtKeyUnknown()
        {
            Assert.That(InputMapping.ToQtKey(Keys.None), Is.EqualTo(InputMapping.QtKeyUnknown));
            Assert.That(InputMapping.ToQtKey(Keys.ProcessKey), Is.EqualTo(InputMapping.QtKeyUnknown));
        }

        [Test]
        public void Keypad_OnlyNumPadKeysAndOperators()
        {
            Assert.That(InputMapping.IsKeypad(Keys.NumPad5), Is.True);
            Assert.That(InputMapping.IsKeypad(Keys.Divide), Is.True);
            Assert.That(InputMapping.IsKeypad(Keys.D5), Is.False);
            Assert.That(InputMapping.IsKeypad(Keys.F1), Is.False);
        }

        // The keys that are not their own canonical form: aliases and the two keys Qt names differently.
        private static Keys Canonical(Keys key) => key switch
        {
            Keys.LShiftKey or Keys.RShiftKey => Keys.ShiftKey,
            Keys.LControlKey or Keys.RControlKey => Keys.ControlKey,
            Keys.LMenu or Keys.RMenu => Keys.Menu,
            Keys.Print => Keys.PrintScreen,
            _ => key,
        };

        [Test]
        public void FromQtKey_InvertsToQtKey_ForEveryKey()
        {
            var checkedKeys = 0;
            foreach (Keys key in System.Enum.GetValues(typeof(Keys)))
            {
                if ((key & Keys.KeyCode) != key || InputMapping.ToQtKey(key) == InputMapping.QtKeyUnknown)
                    continue;
                var modifiers = InputMapping.IsKeypad(key) ? InputMapping.QtKeypad : 0;
                Assert.That(InputMapping.FromQtKey(InputMapping.ToQtKey(key), modifiers), Is.EqualTo(Canonical(key)), key.ToString());
                checkedKeys++;
            }
            Assert.That(checkedKeys, Is.GreaterThan(100));
        }

        [TestCase(InputMapping.QtKeypad)]
        [TestCase(0)]
        public void FromQtKey_KeypadFlagPicksTheKeypadKeys(int keypad)
        {
            Assert.That(InputMapping.FromQtKey('5', keypad), Is.EqualTo(keypad != 0 ? Keys.NumPad5 : Keys.D5));
            Assert.That(InputMapping.FromQtKey('+', keypad), Is.EqualTo(keypad != 0 ? Keys.Add : Keys.Oemplus));
            Assert.That(InputMapping.FromQtKey('/', keypad), Is.EqualTo(keypad != 0 ? Keys.Divide : Keys.OemQuestion));
        }

        [Test]
        public void FromQtKey_ModifiersAreCombinedAsFlags()
        {
            Assert.That(InputMapping.FromQtKey('S', InputMapping.QtControl), Is.EqualTo(Keys.S | Keys.Control));
            Assert.That(InputMapping.FromQtKey('S', InputMapping.QtControl | InputMapping.QtShift | InputMapping.QtAlt), Is.EqualTo(Keys.S | Keys.Control | Keys.Shift | Keys.Alt));
            Assert.That(InputMapping.FromQtKey('S', InputMapping.QtMeta | InputMapping.QtKeypad), Is.EqualTo(Keys.S), "Meta and Keypad give no flag");
            Assert.That(InputMapping.FromQtKey(0x01000012, InputMapping.QtShift), Is.EqualTo(Keys.Left | Keys.Shift));
        }

        [Test]
        public void FromQtKey_ModifierKeyLeavesOutItsOwnFlag()
        {
            Assert.That(InputMapping.FromQtKey(0x01000020, InputMapping.QtShift), Is.EqualTo(Keys.ShiftKey));
            Assert.That(InputMapping.FromQtKey(0x01000021, InputMapping.QtControl | InputMapping.QtShift), Is.EqualTo(Keys.ControlKey | Keys.Shift));
            Assert.That(InputMapping.FromQtKey(0x01000023, InputMapping.QtAlt), Is.EqualTo(Keys.Menu));
        }

        [Test]
        public void FromQtKey_QtSpecialsAndUnknownKeys()
        {
            Assert.That(InputMapping.FromQtKey(0x01000002, InputMapping.QtShift), Is.EqualTo(Keys.Tab | Keys.Shift), "Backtab");
            Assert.That(InputMapping.FromQtKey(0x01000005, InputMapping.QtKeypad), Is.EqualTo(Keys.Return), "keypad Enter");
            Assert.That(InputMapping.FromQtKey(0x01000022, 0), Is.EqualTo(Keys.LWin), "Meta");
            Assert.That(InputMapping.FromQtKey(InputMapping.QtKeyUnknown, InputMapping.QtControl), Is.EqualTo(Keys.None));
            Assert.That(InputMapping.FromQtKey(0x01001103, 0), Is.EqualTo(Keys.None), "AltGr has no vvvv key");
            Assert.That(InputMapping.FromQtKey('!', 0), Is.EqualTo(Keys.None));
        }
    }
}
