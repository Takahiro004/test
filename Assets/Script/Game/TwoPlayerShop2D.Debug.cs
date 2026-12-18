using UnityEngine;
using UnityEngine.InputSystem;

// デバッグモード(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs のいちばん上「デバッグモード」)
// debugMode を ON にして再生すると、試したいことだけをじっくり確かめられるように、次のようにする(再生を止めると元に戻る。シーンの値は変えない):
//  - 棚はスライドしない(shelfSlide を OFF)
//  - 商品は乱雑に置かず、まっすぐ立てて並べる(shelfMessy を OFF)
//  - 棚に並ぶ商品を debugProducts の名前の商品だけにする(空なら全部。名前は表(CSV)・商品の一覧と同じ)。
//    debugMenuItems が CurrentMenu なら この試合の献立の食材、AllMenus なら 献立表の全部の献立の食材も足す(献立をそろえる演出を試す用)。
//    ランクごとの出やすさ(rankWeighting)・山札(randomRefill)は使わない。1種類1つずつ、名前の順に、上の段の左から debugPerRow 個ずつ並べて、
//    並んだら次の段へ。全部の段がうまったら、少し右へずらして上の段からまた並べる(商品どうしは重なってもいい。画面の外へは出さない)。
//    取られたら、同じ場所に同じ商品を補充する。棚を詰めて並べる(shelfPacked)・大きな商品で隣を空ける(shelfBigNoOverlap)・値札は使わない
//  - 棚の商品をマウスでドラッグ＆ドロップして、好きな段・好きな横の位置に置ける(離した所のすぐ下の段の板に乗る。UpdateDebugDrag)。
//    Game の画面を棚の画面(Display 2)にして使う。つかんでいる間にスペースキーを押すと、90度ずつ回る(左回り。離しても、その向きのまま置く。DebugSlot.angle)
//  - 制限時間なし(時間が減らない。タイマーの表示も出さない)
//  - お邪魔なし(子ども kidEnabled・おばあさん grannyEnabled を OFF)
//  - キックのチュートリアル(段ボールイベント boxEventEnabled)なし。キックは初めから使える
//  - エントリー画面なし(showEntryScreen を OFF)。そのため、試合開始のカウントダウン(3・2・1・スタート！)と、
//    献立の紙を大きく出す演出(TwoPlayerShop2D.EntryMenu.cs)も出ない。再生したらすぐ遊べる
// Start(TwoPlayerShop2D.cs)から、商品の表(CSV)を読んだあと・棚に並べる前に呼ぶ
public partial class TwoPlayerShop2D
{
    bool DebugNoTimeLimit => debugMode;

    // デバッグモードの棚の置き場所(1種類1つ)。row = 段(0 が一番上)・x = 棚の左のはしから右のはしまでの割合(0〜1)
    class DebugSlot { public int row; public float x; public float angle; }   // angle = 置く向き(度。スペースキーで 90 度ずつ)

    // デバッグモードで、その場所に置く向き(PutOnShelf から。デバッグモードでなければ angle のまま)
    float DebugSlotAngle(ShelfSlot slot, float angle)
    {
        if (!DebugLayout) return angle;
        int i = slots.IndexOf(slot);
        return i >= 0 && i < debugSlots.Count ? debugSlots[i].angle : angle;
    }
    readonly System.Collections.Generic.List<DebugSlot> debugSlots = new System.Collections.Generic.List<DebugSlot>();
    bool DebugLayout => debugMode && debugSlots.Count > 0;
    GameObject debugDragGo;
    Vector3 debugDragOffset;

    // デバッグモード: 棚に初めて置いた商品の、表(CSV)の大きさと、実際の大きさ(画面の上の縦横)を Console に出す。
    // 表の値が効いているか確かめる用(3Dモデルは「モデルの大きさ」、絵・図形は「大きさ」を使う)
    void LogDebugSize(GameObject go, ProductInfo info)
    {
        string used = info.model != null ? $"モデルの大きさ {info.modelSize}" : $"大きさ {info.size}";
        string real = ShapeRect(go, out Rect r) ? $"{r.width:0.00} x {r.height:0.00}" : "(測れない)";
        string model = info.model != null ? $"3Dモデル {info.model.name}" : (info.sprite != null ? $"絵 {info.sprite.name}" : "仮の図形");
        Debug.Log($"[Shop2D] デバッグ: {info.name}({model}) 表の{used} → 画面の上の大きさ {real}(当たり判定の縦横)");
    }

    // デバッグモードの棚の i 番目の場所(ShelfSlotPosition と同じ決まり: 棚を出すときは板の上の面・出さないときは段の真ん中)
    Vector2 DebugSlotPosition(int i)
    {
        var d = debugSlots[i];
        Rect a = ShelfArea();
        int rows = ShelfRows;
        float cellH = a.height / rows;
        int row = Mathf.Clamp(d.row, 0, rows - 1);
        Vector2 shift = ProductShift(row);
        float x = a.xMin + a.width * d.x + shift.x;
        float rowTop = a.yMax - cellH * row + shift.y;
        if (!showShelf) return new Vector2(x, rowTop - cellH / 2f);
        return new Vector2(x, rowTop - cellH + shelfBoardThickness);
    }

    // マウスの位置(棚の画面のゲームの中の位置。z = 0 の面)。取れなければ false
    bool DebugMouseWorld(out Vector3 world)
    {
        world = Vector3.zero;
        var mouse = Mouse.current;
        if (mouse == null || switcher == null || screenShop < 0 || screenShop >= switcher.screens.Length) return false;
        var cam = switcher.screens[screenShop].camera;
        if (cam == null) return false;
        Vector2 sp = mouse.position.ReadValue();
#if !UNITY_EDITOR
        // ビルドしてモニターを何台も使うときは、マウスがどのモニターにあるかを見る(棚のモニターの上だけ)
        if (Display.displays.Length > 1)
        {
            Vector3 rel = Display.RelativeMouseAt(new Vector3(sp.x, sp.y, 0f));
            if (rel != Vector3.zero)
            {
                if ((int)rel.z != cam.targetDisplay) return false;
                sp = rel;
            }
        }
#endif
        Ray ray = cam.ScreenPointToRay(sp);
        if (Mathf.Abs(ray.direction.z) < 0.0001f) return false;
        float t = -ray.origin.z / ray.direction.z;
        world = ray.origin + ray.direction * t;
        world.z = 0f;
        return true;
    }

    // マウスで棚の商品をドラッグ＆ドロップする(LateUpdate から毎フレーム)
    void UpdateDebugDrag()
    {
        if (!DebugLayout) return;
        var mouse = Mouse.current;
        if (mouse == null) return;
        bool haveWorld = DebugMouseWorld(out Vector3 world);

        // 押した: マウスの下の、棚に置いてある商品をつかむ
        if (mouse.leftButton.wasPressedThisFrame && haveWorld && debugDragGo == null)
        {
            foreach (var col in Physics2D.OverlapPointAll(world, 1 << layerShop))
            {
                if (col == null || !products.TryGetValue(col, out var go) || go == null || !slotOf.ContainsKey(go)) continue;
                debugDragGo = go;
                debugDragOffset = go.transform.position - world;
                break;
            }
        }
        if (debugDragGo == null) return;
        if (!slotOf.TryGetValue(debugDragGo, out var slot)) { debugDragGo = null; return; }   // プレイヤーが取った

        // ドラッグ中: マウスについていく
        if (mouse.leftButton.isPressed)
        {
            // スペースキー: つかんだ所を中心に 90 度回す(左回り)
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                int si = slots.IndexOf(slot);
                if (si >= 0 && si < debugSlots.Count) debugSlots[si].angle = Mathf.Repeat(debugSlots[si].angle + 90f, 360f);
                debugDragGo.transform.rotation = Quaternion.Euler(0f, 0f, 90f) * debugDragGo.transform.rotation;
                debugDragOffset = Quaternion.Euler(0f, 0f, 90f) * debugDragOffset;
            }
            if (haveWorld) debugDragGo.transform.position = new Vector3(world.x + debugDragOffset.x, world.y + debugDragOffset.y, debugDragGo.transform.position.z);
            return;
        }

        // 離した: 商品の下のはしのすぐ下の段の板に乗せる(横は離した所。棚の中に収める)
        int i = slots.IndexOf(slot);
        if (i >= 0 && i < debugSlots.Count)
        {
            Rect a = ShelfArea();
            int rows = ShelfRows;
            float cellH = a.height / rows;
            float bottom = ShapeRect(debugDragGo, out Rect r) ? r.yMin : debugDragGo.transform.position.y;
            int best = rows - 1;
            for (int row = 0; row < rows; row++)
            {
                float boardY = a.yMax - cellH * row + ProductShift(row).y - cellH + (showShelf ? shelfBoardThickness : cellH / 2f);
                if (boardY <= bottom + cellH * 0.5f) { best = row; break; }   // 上の段から見て、最初に下にある板
            }
            debugSlots[i].row = best;
            debugSlots[i].x = Mathf.Clamp01((debugDragGo.transform.position.x - a.xMin - ProductShift(best).x) / Mathf.Max(0.01f, a.width));
            slot.pos = ShelfSlotPosition(i);
            PutOnShelf(debugDragGo, slot);
        }
        debugDragGo = null;
    }

    void ApplyDebugMode()
    {
        if (!debugMode) return;
        shelfSlide = false;
        shelfMessy = false;
        shelfMessyScatter = false;
        shelfPacked = false;
        shelfBigNoOverlap = false;
        randomRefill = false;
        showPriceTags = false;
        kidEnabled = false;
        grannyEnabled = false;
        boxEventEnabled = false;
        showEntryScreen = false;   // エントリー画面・カウントダウン・献立の紙の演出なし
        showGameTimer = false;
        rankWeighting = false;

        // 出したい商品だけにする(Debug Products の名前と、Debug Menu Items の献立の食材)
        var want = new System.Collections.Generic.HashSet<string>();
        if (debugProducts != null)
            foreach (var n in debugProducts) if (!string.IsNullOrWhiteSpace(n)) want.Add(n.Trim());
        if (debugMenuItems == DebugMenuItems.CurrentMenu && currentMenu != null && currentMenu.ingredients != null)
            foreach (var n in currentMenu.ingredients) if (!string.IsNullOrWhiteSpace(n)) want.Add(n.Trim());   // この試合の献立(ChooseMenu で選んだもの)
        if (debugMenuItems == DebugMenuItems.AllMenus && menuList != null)
            foreach (var m in menuList)
                if (m != null && m.ingredients != null)
                    foreach (var n in m.ingredients) if (!string.IsNullOrWhiteSpace(n)) want.Add(n.Trim());
        if (want.Count > 0 && productList != null)
        {
            var list = new System.Collections.Generic.List<ProductInfo>();
            var found = new System.Collections.Generic.HashSet<string>();
            foreach (var info in productList)
                if (info != null && want.Contains(info.name)) { list.Add(info); found.Add(info.name); }
            foreach (var n in want)
                if (!found.Contains(n)) Debug.LogWarning($"[Shop2D] デバッグモード: 商品「{n}」が商品の一覧にありません(名前を確かめてください)");
            if (list.Count > 0) productList = list.ToArray();
            else if (want.Count > 0) Debug.LogWarning("[Shop2D] デバッグモード: Debug Products の商品が1つも見つからないので、全部の商品を出します");
        }
        // 並べ方: 上の段の左から debugPerRow 個ずつ。全部の段がうまったら少し右へずらして上からまた
        debugSlots.Clear();
        int perRow = Mathf.Max(1, debugPerRow), rows = ShelfRows, total = productList?.Length ?? 0;
        for (int k = 0; k < total; k++)
        {
            int inRound = k % (perRow * rows), round = k / (perRow * rows);
            float x = (inRound % perRow + 0.5f) / perRow + round * 0.5f / perRow / 3f;
            debugSlots.Add(new DebugSlot { row = inRound / perRow, x = Mathf.Clamp(x, 0.02f, 0.98f) });
        }
        Debug.Log($"[Shop2D] デバッグモード: 棚のスライドなし・まっすぐ並べる・制限時間なし・お邪魔なし・段ボールイベントなし・エントリー画面なし・商品 {productList?.Length ?? 0} 種類");
    }
}
