using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using VL.Qt.Elements;
using VL.Qt.Wire;

namespace VL.Qt.Tests.TextStyling
{
    /// <summary>TextRole is the slot of a role style on a Rich Text element: its values are those of protocol.h vlqt_text_role.</summary>
    public class TextRoleTests
    {
        [Test]
        public void ValuesAreTheWireSlots()
        {
            var wire = typeof(Protocol.TextRole).GetFields(BindingFlags.Public | BindingFlags.Static)
                .ToDictionary(f => f.Name, f => Convert.ToInt32(f.GetRawConstantValue()));
            var roles = Enum.GetValues<TextRole>().Where(r => r != TextRole.None).ToDictionary(r => r.ToString(), r => (int)r);
            Assert.That(roles, Is.EquivalentTo(wire));
            Assert.That((int)TextRole.None, Is.EqualTo(0), "slot 0 is the Style pin");
        }
    }
}
