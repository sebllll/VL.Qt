using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Drawing;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Wire;
using static Pixels;
using Rec = WidgetRec;
using Rig = WidgetRig;

// ItemDelegate, CheckDelegate, RadioDelegate and SwitchDelegate: raw protocol against QtNative with the base style, like ButtonWidgetsTest.
// Created and drawn (pixels of the grab), clicks (ItemDelegate, RadioDelegate: EVENT_CLICK, the radio does not toggle itself), toggles
// (CheckDelegate, SwitchDelegate: EVENT_VALUE bool, SET VALUE without echo), HIGHLIGHTED tints the frame, the icon (IMAGE) shows an image
// resource left of the text. Grabs go to build/smoke/.
[TestFixture, NonParallelizable]
public static class DelegateWidgetsTest
{
    /// <summary>The four delegates: frame, clicks, toggles without echo, HIGHLIGHTED, disabled.</summary>
    [Test, Category("delegate-widgets")]
    public static void DelegateWidgets() => Scenario.Run(RunWidgets);

    /// <summary>The icon: an image resource left of the text, removed by 0, an unknown id is rejected.</summary>
    [Test, Category("delegate-icon")]
    public static void DelegateIcon() => Scenario.Run(RunIcon);

    private static bool IsRgb(Color c, uint rgb) => Near(c, (int)(rgb >> 16) & 0xFF, (int)(rgb >> 8) & 0xFF, (int)rgb & 0xFF);

    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    // Red pixels at the place of the icon (108..128, 110..130 of the row at 100, 100); the text there differs by platform font.
    private static int IconPixels(Bitmap a)
    {
        int n = 0;
        for (int y = 110; y < 130; y += 2)
            for (int x = 108; x < 128; x += 2)
            {
                var p = Px(a, x, y);
                if (p.R > 200 && p.G < 60 && p.B < 60)
                    n++;
            }
        return n;
    }

    private static string S(List<Rec> recs) => string.Join("; ", recs.ConvertAll(r => $"ev{r.Event} h{r.Handle} [{string.Join(",", r.Payload)}]"));

    private static uint Clicks(List<Rec> recs, uint handle)
    {
        uint c = 0;
        foreach (var r in recs)
            if (r.Event == Protocol.EventId.Click && r.Handle == handle) c += r.U32;
        return c;
    }

    private static List<Rec> Values(List<Rec> recs, uint handle) => recs.FindAll(r => r.Event == Protocol.EventId.Value && r.Handle == handle);

    private static bool IsBool(List<Rec> recs, uint handle, bool expected)
    {
        var v = Values(recs, handle);
        return v.Count == 1 && v[0].ValueType == Protocol.ValueType.Bool && v[0].Payload.Length == 5 && v[0].Payload[4] == (expected ? 1 : 0);
    }

    private static void RunWidgets(Scenario s)
    {
        const uint I = 1, C = 2, R = 3, W = 4, HI = 41, HC = 42, HR = 43, HW = 44;
        var r = new Rig(s, "VL.Qt delegate widgets test");
        // 300 x 40 rows at x = 100: Item y 100, Check y 200, Radio y 300, Switch y 400.
        r.Widget(I, Protocol.ElementType.ItemDelegate, HI, 100, 100, 300, 40, "Item", 0);
        r.Widget(C, Protocol.ElementType.CheckDelegate, HC, 100, 200, 300, 40, "Check", 1);
        r.Widget(R, Protocol.ElementType.RadioDelegate, HR, 100, 300, 300, 40, "Radio", 2);
        r.Widget(W, Protocol.ElementType.SwitchDelegate, HW, 100, 400, 300, 40, "Switch", 3);
        r.Cmd.SetBool(C, Protocol.PropertyId.Value, true);
        r.Cmd.SetBool(R, Protocol.PropertyId.Value, false);
        r.Apply("delegates create");
        r.Away();

        s.Check(NativeTest.vlqt_test_handler_count(r.W, I) == 0, "no Interactive handlers needed for clicks");
        using (var a = s.Grab(r.W, "delegate-widgets0.png"))
        {
            // the frame is the row; the indicator sits at the right (x 378..392 for a 14 px indicator and 8 px padding)
            s.Check(IsRgb(Px(a, 300, 120), 0x383838), $"ItemDelegate frame drawn ({Hex(Px(a, 300, 120))})");
            s.Check(IsRgb(Px(a, 300, 220), 0x383838), $"CheckDelegate frame drawn ({Hex(Px(a, 300, 220))})");
            s.Check(IsRgb(Px(a, 381, 225), 0x2A2A2A), $"CheckDelegate box at the right ({Hex(Px(a, 381, 225))})");
            s.Check(IsRgb(Px(a, 385, 320), 0x2A2A2A), $"RadioDelegate circle at the right, unchecked ({Hex(Px(a, 385, 320))})");
        }

        // ItemDelegate click: EVENT_CLICK once, nothing else.
        r.Click(250, 120);
        var recs = r.Frame();
        s.Check(Clicks(recs, HI) == 1, $"ItemDelegate click -> CLICK 1 ({S(recs)})");
        r.Away();
        recs = r.Frame();
        s.Check(Clicks(recs, HI) == 0, $"click is sent once ({S(recs)})");

        // RadioDelegate: a click is EVENT_CLICK and does not toggle; the state comes from VALUE only.
        r.Click(250, 320);
        recs = r.Frame();
        s.Check(Clicks(recs, HR) == 1 && Values(recs, HR).Count == 0, $"RadioDelegate click -> CLICK 1, no VALUE ({S(recs)})");
        r.Away();
        using (var a = s.Grab(r.W, "delegate-widgets1.png"))
            s.Check(IsRgb(Px(a, 385, 320), 0x2A2A2A), $"click does not check the radio ({Hex(Px(a, 385, 320))})");
        r.Cmd.SetBool(R, Protocol.PropertyId.Value, true);
        r.Apply("radio checked");
        r.Frame(3);
        using (var a = s.Grab(r.W, "delegate-widgets2.png"))
            s.Check(IsRgb(Px(a, 385, 320), 0xE0E0E0), $"VALUE true: dot drawn ({Hex(Px(a, 385, 320))})");

        // CheckDelegate: a click toggles (EVENT_VALUE bool false, it started checked), SET VALUE sends nothing back.
        r.Click(250, 220);
        recs = r.Frame();
        s.Check(IsBool(recs, HC, false), $"CheckDelegate click -> one EVENT_VALUE false ({S(recs)})");
        r.Away();
        recs = r.Frame();
        s.Check(Values(recs, HC).Count == 0, $"sent once ({S(recs)})");
        r.Cmd.SetBool(C, Protocol.PropertyId.Value, true);
        r.Apply("check set value");
        recs = r.Frame();
        recs.AddRange(r.Frame());
        s.Check(Values(recs, HC).Count == 0, $"SET VALUE gives no EVENT_VALUE ({S(recs)})");

        // SwitchDelegate: a click flips it.
        r.Click(250, 420);
        recs = r.Frame();
        s.Check(IsBool(recs, HW, true), $"SwitchDelegate click -> one EVENT_VALUE true ({S(recs)})");
        r.Click(250, 420);
        recs = r.Frame();
        s.Check(IsBool(recs, HW, false), $"SwitchDelegate second click -> one EVENT_VALUE false ({S(recs)})");
        r.Away();

        // HIGHLIGHTED tints the frame with the TrackFill colour (bluish) and sends nothing.
        r.Cmd.SetBool(I, Protocol.PropertyId.Highlighted, true);
        r.Cmd.SetBool(W, Protocol.PropertyId.Highlighted, true);
        r.Apply("highlighted");
        r.Frame(3);
        using (var a = s.Grab(r.W, "delegate-widgets3.png"))
        {
            var p = Px(a, 300, 120);
            s.Check(p.B > p.R + 20, $"ItemDelegate highlighted: frame tinted ({Hex(p)})");
            p = Px(a, 300, 420);
            s.Check(p.B > p.R + 20, $"SwitchDelegate highlighted: frame tinted ({Hex(p)})");
            s.Check(IsRgb(Px(a, 300, 220), 0x383838), $"not highlighted stays plain ({Hex(Px(a, 300, 220))})");
        }
        r.Cmd.SetBool(I, Protocol.PropertyId.Highlighted, false);
        r.Apply("highlighted off");
        r.Frame(3);
        using (var a = s.Grab(r.W, "delegate-widgets4.png"))
            s.Check(IsRgb(Px(a, 300, 120), 0x383838), $"highlighted off: plain again ({Hex(Px(a, 300, 120))})");

        // Disabled: no click, no toggle.
        r.Cmd.SetBool(I, Protocol.PropertyId.Enabled, false);
        r.Cmd.SetBool(C, Protocol.PropertyId.Enabled, false);
        r.Apply("disabled");
        r.Click(250, 120);
        r.Click(250, 220);
        recs = r.Frame();
        s.Check(Clicks(recs, HI) == 0 && Values(recs, HC).Count == 0, $"disabled -> no click, no toggle ({S(recs)})");

        foreach (var id in new[] { I, C, R, W })
            r.Cmd.Destroy(id);
        r.Apply("delegates destroy");
        r.Finish();
    }

    private static void RunIcon(Scenario s)
    {
        const uint I = 1, HI = 41;
        var r = new Rig(s, "VL.Qt delegate icon test");
        r.Widget(I, Protocol.ElementType.ItemDelegate, HI, 100, 100, 300, 40, "Row", 0);
        r.Apply("item create");

        // A solid red 32 x 32 image (RGBA8, premultiplied).
        s.Check(Native.vlqt_res_create(Protocol.ResourceKind.Image, out var img) == 0, "res_create");
        var data = new byte[32 * 32 * 4];
        for (int p = 0; p < data.Length; p += 4)
        {
            data[p] = 255;
            data[p + 3] = 255;
        }
        s.Check(Native.ImageSetPixels(img, new Native.vlqt_pixel_desc { width = 32, height = 32, format = 7, premultiplied = 1 }, data) == 0, "image set pixels");
        s.Check(Native.vlqt_res_wait(img, 10000) == Protocol.ResourceState.Ready, "image ready");

        r.Away();
        using (var a = s.Grab(r.W, "delegate-icon0.png"))
            s.Check(IconPixels(a) == 0, $"no icon: nothing red at its place ({IconPixels(a)} pixels)");

        // The icon is a 20 px square (1.5 x the 13 px text, at least 16) at the left padding (8), centred vertically.
        r.Cmd.SetU64(I, Protocol.PropertyId.Image, img);
        r.Apply("icon set");
        r.Frame(3);
        using (var a = s.Grab(r.W, "delegate-icon1.png"))
        {
            var p = Px(a, 118, 120);
            s.Check(p.R > 200 && p.G < 60 && p.B < 60, $"icon drawn left of the text ({Hex(p)})");
            s.Check(IsRgb(Px(a, 300, 120), 0x383838), $"frame beside it unchanged ({Hex(Px(a, 300, 120))})");
        }

        r.Cmd.SetU64(I, Protocol.PropertyId.Image, 0);
        r.Apply("icon removed");
        r.Frame(3);
        using (var a = s.Grab(r.W, "delegate-icon2.png"))
            s.Check(IconPixels(a) == 0, $"Image 0 removes the icon ({IconPixels(a)} red pixels)");

        // An unknown resource id is rejected and leaves the delegate as it was.
        r.Cmd.SetU64(I, Protocol.PropertyId.Image, 0x7777000000009ul);
        var rc = Native.Apply(r.W, r.Cmd.EndFrame());
        r.Cmd.Clear();
        s.Check(rc != 0, $"unknown image id is rejected ({rc})");

        r.Cmd.Destroy(I);
        r.Apply("item destroy");
        Native.vlqt_res_release(img);
        r.Finish();
    }
}
