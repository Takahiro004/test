using UnityEngine;
using UnityEngine.InputSystem;

// コントローラー/キーボードの入力(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs)
public partial class TwoPlayerShop2D
{
    // ---------- 入力(コントローラー優先 + キーボード予備) ----------

    // 1P/2P のコントローラー。F2 で登録したものがあればそれ、無ければ最初に A を押した方が 1P(TwoPlayerShop2D.Pads.cs)
    Gamepad PadOf(int playerIndex)
    {
        return playerIndex == 0 ? pad1 : pad2;
    }

    int PadCount => Gamepad.all.Count;

    Keyboard Kb => useKeyboard ? Keyboard.current : null;

    Vector2 StickOrDpad(Gamepad pad)
    {
        Vector2 v = pad.leftStick.ReadValue();
        if (v.magnitude < stickDeadzone) v = Vector2.zero;
        if (v == Vector2.zero) v = pad.dpad.ReadValue();   // 十字キーでも動かせる
        return v;
    }

    Vector2 GetMove1P()
    {
        var k = Kb;
        if (k != null)
        {
            var kv = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
                                 (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
            if (kv != Vector2.zero) return kv;
        }

        var pad = PadOf(0);
        return pad != null ? StickOrDpad(pad) : Vector2.zero;
    }

    Vector2 GetMove2P()
    {
        var k = Kb;
        if (k != null)
        {
            var kv = new Vector2((k.rightArrowKey.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed ? 1 : 0),
                                 (k.upArrowKey.isPressed ? 1 : 0) - (k.downArrowKey.isPressed ? 1 : 0));
            if (kv != Vector2.zero) return kv;
        }

        var pad = PadOf(1);
        return pad != null ? StickOrDpad(pad) : Vector2.zero;
    }

    bool Grab1PPressed()
    {
        var pad = PadOf(0);
        if (pad != null && pad.buttonSouth.wasPressedThisFrame) return true;   // Aボタン
        if (debugDragGo != null) return false;   // デバッグモードでマウスで商品をつかんでいる間のスペースキーは回転(TwoPlayerShop2D.Debug.cs)
        var k = Kb;
        return k != null && k.spaceKey.wasPressedThisFrame;
    }

    // キック: Xボタン(キーボード予備: 1P Q / 2P 右Shift)。2026-12-04 プログラマー: LB は回転(反時計回り)にしたので X に
    bool Kick1PPressed()
    {
        var pad = PadOf(0);
        if (pad != null && pad.buttonWest.wasPressedThisFrame) return true;
        var k = Kb;
        return k != null && k.qKey.wasPressedThisFrame;
    }

    bool Kick2PPressed()
    {
        var pad = PadOf(1);
        if (pad != null && pad.buttonWest.wasPressedThisFrame) return true;
        var k = Kb;
        return k != null && k.rightShiftKey.wasPressedThisFrame;
    }

    // 回す: RB = 時計回り(+1) / LB = 反時計回り(-1)。どちらも押していなければ 0
    // (キーボード予備: 1P E 時計回り・R 反時計回り / 2P 右Ctrl 時計回り・右Alt 反時計回り)
    int RotateDir(int playerIndex, bool held)
    {
        int dir = 0;
        var pad = PadOf(playerIndex);
        if (pad != null)
        {
            if (held ? pad.rightShoulder.isPressed : pad.rightShoulder.wasPressedThisFrame) dir += 1;
            if (held ? pad.leftShoulder.isPressed : pad.leftShoulder.wasPressedThisFrame) dir -= 1;
        }
        var k = Kb;
        if (k != null && dir == 0)
        {
            var cw = playerIndex == 0 ? k.eKey : k.rightCtrlKey;
            var ccw = playerIndex == 0 ? k.rKey : k.rightAltKey;
            if (held ? cw.isPressed : cw.wasPressedThisFrame) dir += 1;
            if (held ? ccw.isPressed : ccw.wasPressedThisFrame) dir -= 1;
        }
        return dir;
    }

    bool Grab2PPressed()
    {
        var pad = PadOf(1);
        if (pad != null && pad.buttonSouth.wasPressedThisFrame) return true;   // Aボタン
        var k = Kb;
        return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
    }
}
