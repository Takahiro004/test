using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 献立がそろったときの演出「料理ができあがる」(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「献立ミッション」→ Menu Dish Fx …)
// そろえた人の袋の画面だけに出す(相手の画面には出ない)。.Menu.cs の CheckMenuMission から StartMenuDishFx。
//  0. 最後の食材のキラキラが終わるまで待つ(+ Menu Dish Fx Pause 秒)
//  1. 画面が少し暗くなり、下の帯の食材のアイコンが、画面の真ん中へくるくる回りながら飛んでくる(帯のアイコンは消える。そのあとも出さない)
//  2. 真ん中に集まったら「ボフン」: 白い光がぱっと広がり、けむりのつぶが散る
//  3. けむりの中から料理の3Dモデルが、ぽんと大きく出て、うしろに光のすじが回る。料理はゆっくり回り続ける
//     (お皿が真横から見えないように、手前に Menu Dish Fx Tilt 度かたむける)
//  5. 最後に料理が、袋の画面のメモ用紙(料理の絵を出す所)へ小さくなりながら飛んでいき、着いたらメモが「○○完成！」・料理の絵・「金額UP！」に変わる
//     (着くまではメモは前のまま。Player.memoDoneShown。着いた所にキラキラ)。ほかの物(文字・光・暗い幕)は飛んでいく間に消える
//  4. 上に「○○完成！」、下に「これから入れる商品の 金額UP！」(何倍かは書かない)。Menu Dish Fx Time 秒たったら小さくなって消える
//  - 料理のモデルは Assets/Resources/Dishes/ の .fbx(献立名 → ファイル名は下の DishModelFiles)。
//    モデルが無い献立は、モデルの代わりに大きな星(光)を出す(ほかは同じ)
//  - Menu Dish Fx が OFF なら、前の文字だけの「○○完成！」(MenuCompletePopup)
// (2026-12-18 プログラマー: 献立がそろったときの演出の案 B「料理ができあがる」)
public partial class TwoPlayerShop2D
{
    // 献立名 → Resources/Dishes/ の中のファイル名(拡張子なし)
    static readonly Dictionary<string, string> DishModelFiles = new Dictionary<string, string>
    {
        { "カレー", "Dish_Curry" },
        { "ベーコンエッグ", "Dish_BaconEgg" },
        { "海鮮丼", "Dish_Kaisendon" },
        { "肉じゃが", "Dish_Nikujaga" },
        { "えびサラダ", "Dish_EbiSalad" },
    };

    static Sprite dishRaySprite;

    void StartMenuDishFx(Player p, MenuRecipe menu)
    {
        if (menuDishFx) StartCoroutine(MenuDishFxRoutine(p, menu));
        else StartCoroutine(MenuCompletePopup(p, menu.name));
    }

    GameObject LoadDishModel(string menuName)
    {
        string file = menuName != null && DishModelFiles.TryGetValue(menuName, out var f) ? f : null;
        if (file == null) return null;
        var prefab = Resources.Load<GameObject>("Dishes/" + file);
        if (prefab == null) Debug.Log($"[Shop2D] 料理のモデル Resources/Dishes/{file} が無いので、星を出す");
        return prefab;
    }

    class DishPuff { public Transform tr; public SpriteRenderer sr; public Vector2 pos, vel; public float size, life, age; }

    IEnumerator MenuDishFxRoutine(Player p, MenuRecipe menu)
    {
        // 最後の食材が帯にはまったときのキラキラ(Menu Sparkle)が終わるまで待ってから始める(重なって見えにくかったため)。
        // 待つ時間 = キラキラの長さ + Menu Dish Fx Pause
        float wait = (menuSparkle ? Mathf.Max(0.2f, menuSparkleTime) : 0f) + Mathf.Max(0f, menuDishFxPause);
        if (wait > 0f) yield return new WaitForSeconds(wait);
        int layer = p.layer;
        Rect vis = PlayerVisibleRect(p);
        float W = vis.width, H = vis.height;
        float S = Mathf.Min(W, H);
        var root = new GameObject("MenuDishFx").transform;
        root.position = new Vector3(vis.center.x, vis.center.y, 0f);
        root.gameObject.layer = layer;
        // 料理の真ん中(画面の真ん中より少し上)
        Vector3 center = new Vector3(0f, H * 0.04f, 0f);
        // 手前の位置(奥行き z)。料理のモデルは、袋の商品・手のモデルより手前に出す(奥にあると、重なった所が商品に隠れた)。
        // 文字とけむりは、料理よりさらに手前(カメラのすぐ前)に置く
        float nearZ = -9.5f;
        if (switcher != null && p.screen >= 0 && p.screen < switcher.screens.Length && switcher.screens[p.screen].camera != null)
        {
            var cam = switcher.screens[p.screen].camera;
            nearZ = cam.transform.position.z + cam.nearClipPlane + 0.05f;
        }
        float frontZ = nearZ + 0.05f;   // 文字・けむり・光
        float glowUnit = 1f / GetSoftGlowSprite().bounds.size.x;   // ふんわりした光の絵を、大きさ 1 にする倍率

        // 暗い幕
        var dark = MakeBagPart("Dark", root, layer, new Color(0f, 0f, 0f, 0f), 2460, false);
        dark.localPosition = Vector3.zero;
        dark.localScale = new Vector3(W * 1.2f, H * 1.2f, 1f);
        var darkSr = dark.GetComponent<SpriteRenderer>();
        float darkMax = Mathf.Clamp01(menuDishFxDark);

        // ---------- 1. 食材のアイコンが真ん中へ飛んでくる ----------
        var flyers = new List<(Transform tr, Vector3 start, float fit)>();
        var panel = menuPanels[p == p1 ? 0 : 1];
        int n = menu.ingredients != null ? menu.ingredients.Length : 0;
        for (int k = 0; k < n; k++)
        {
            SpriteRenderer src = panel != null && panel.icons != null && k < panel.icons.Length ? panel.icons[k] : null;
            Sprite sprite = src != null ? src.sprite : null;
            if (sprite == null || sprite == GetSquareSprite()) continue;   // 画像の無い食材(名前の札)は飛ばさない
            var t = MakeBagPart($"Fly_{k}", root, layer, Color.white, 2470, false);
            var sr = t.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            Vector3 pos0 = src.bounds.center - root.position;
            pos0.z = 0f;
            float startSize = Mathf.Max(src.bounds.size.x, src.bounds.size.y);
            if (pos0.y < -H * 0.6f || pos0.y > H * 0.6f) pos0 = new Vector3((k - (n - 1) / 2f) * W * 0.25f, -H * 0.42f, 0f);   // 帯が画面の外なら下から
            t.localPosition = pos0;
            float fit = 1f / Mathf.Max(0.01f, Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
            t.localScale = Vector3.one * startSize * fit;
            flyers.Add((t, pos0, fit));
        }
        p.menuIconsUsed = true;   // 帯のアイコンは消す(飛んでいくアイコンに入れ替わる。.Menu.cs の UpdateMenuPanel)
        const float flyTime = 0.75f, stagger = 0.08f;
        float flyAll = flyTime + stagger * Mathf.Max(0, flyers.Count - 1);
        for (float time = 0f; time < flyAll; time += Time.deltaTime)
        {
            if (root == null) { p.memoDoneShown = true; yield break; }
            darkSr.color = new Color(0f, 0f, 0f, darkMax * Mathf.Clamp01(time / 0.25f));
            for (int k = 0; k < flyers.Count; k++)
            {
                var (tr, start, fit) = flyers[k];
                float t = Mathf.Clamp01((time - stagger * k) / flyTime);
                float e = t * t * (3f - 2f * t);
                // まず少しふわっと上がって大きくなり、弧をえがいて真ん中へ吸いこまれる
                Vector3 side = new Vector3((k - (flyers.Count - 1) / 2f) * S * 0.18f, S * 0.12f, 0f);
                Vector3 a = Vector3.Lerp(start, start + side, e), b = Vector3.Lerp(start + side, center, e);
                tr.localPosition = Vector3.Lerp(a, b, e);
                float sz = Mathf.Lerp(S * 0.16f, S * 0.05f, e * e) * Mathf.Clamp01(t * 6f + 0.3f);
                tr.localScale = Vector3.one * sz * fit;
                tr.localRotation = Quaternion.Euler(0f, 0f, e * 540f * (k % 2 == 0 ? 1f : -1f));
            }
            yield return null;
        }
        foreach (var f in flyers) if (f.tr != null) Destroy(f.tr.gameObject);

        // ---------- 2. ボフン ----------
        var flash = MakeBagPart("Flash", root, layer, Color.white, 2485, false);
        flash.GetComponent<SpriteRenderer>().sprite = GetSoftGlowSprite();
        flash.localPosition = new Vector3(center.x, center.y, frontZ);
        var flashSr = flash.GetComponent<SpriteRenderer>();
        var puffs = new List<DishPuff>();
        for (int k = 0; k < 18; k++)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float spd = S * Random.Range(0.35f, 0.8f);
            var t = MakeBagPart("Puff", root, layer, Color.white, 2484, false);
            var sr = t.GetComponent<SpriteRenderer>();
            sr.sprite = GetSoftGlowSprite();
            float g = Random.Range(0.85f, 1f);
            sr.color = new Color(g, g, g, 0.95f);
            puffs.Add(new DishPuff { tr = t, sr = sr, pos = center, vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd, size = S * Random.Range(0.16f, 0.28f), life = Random.Range(0.55f, 0.9f) });
        }

        // ---------- 3. 料理(モデル)と光のすじ ----------
        var rays = MakeBagPart("Rays", root, layer, new Color(1f, 0.88f, 0.35f, 0f), 2475, false);
        rays.GetComponent<SpriteRenderer>().sprite = GetDishRaySprite();
        rays.localPosition = center;
        var raysSr = rays.GetComponent<SpriteRenderer>();
        var glow = MakeBagPart("Glow", root, layer, new Color(1f, 0.95f, 0.6f, 0f), 2476, false);
        glow.GetComponent<SpriteRenderer>().sprite = GetSoftGlowSprite();
        glow.localPosition = center;
        var glowSr = glow.GetComponent<SpriteRenderer>();

        float dishSize = W * Mathf.Clamp(menuDishFxSize, 0.1f, 1f);
        Transform spin = null;          // 縦の軸で回す入れ物
        Transform dishHolder = null;    // 大きさを変える入れ物
        float dishUnit = 1f;            // dishHolder の中身を、大きさ 1 にする倍率(星の絵のとき)
        var prefab = LoadDishModel(menu.name);
        if (prefab != null)
        {
            dishHolder = new GameObject("Dish").transform;
            dishHolder.SetParent(root, false);
            dishHolder.localPosition = center;
            var tilt = new GameObject("Tilt").transform;   // 手前にかたむける
            tilt.SetParent(dishHolder, false);
            spin = new GameObject("Spin").transform;
            spin.SetParent(tilt, false);
            var model = Instantiate(prefab, spin);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(menuDishFxModelRotation) * prefab.transform.localRotation;
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                // モデルの真ん中を回す軸に合わせ、横はばが dishSize になる大きさ(大きさ 1 の入れ物の中で)
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float k = 1f / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
                model.transform.localScale = prefab.transform.localScale * k;
                Vector3 c = spin.InverseTransformPoint(b.center);
                model.transform.localPosition = -c * k;
                UseSpriteOrder(renderers);   // 絵と同じ sortingOrder の順で描く(TwoPlayerShop2D.Products.cs)
                foreach (var r in renderers) r.sortingOrder = 2480;
            }
            tilt.localRotation = Quaternion.Euler(-menuDishFxTilt, 0f, 0f);   // 大きさを測ったあとで、手前にかたむける
            SetLayer(dishHolder.gameObject, layer);
            // 手前に出す: 奥のはしが z = 0 より手前(袋の商品のモデル・手のモデルより手前)。ただしカメラより奥(文字よりは奥)
            float dishZ = -(dishSize * 0.8f + 0.3f);
            dishZ = Mathf.Max(dishZ, frontZ + 0.1f + dishSize * 0.8f);
            dishHolder.localPosition = new Vector3(center.x, center.y, dishZ);
            dishHolder.localScale = Vector3.zero;
        }
        else
        {
            // モデルが無い献立: 大きな星
            dishHolder = MakeBagPart("Star", root, layer, new Color(1f, 0.85f, 0.25f), 2480, false);
            dishHolder.GetComponent<SpriteRenderer>().sprite = GetSparkleStarSprite();
            dishUnit = 1.3f / GetSparkleStarSprite().bounds.size.x;
            dishHolder.localPosition = center;
            dishHolder.localScale = Vector3.zero;
        }

        // ---------- 4. 文字 ----------
        string titleText = $"{menu.name} 完成！";
        string bonusText = "これから入れる商品の\n金額UP！";   // 何倍かは書かない(2026-12-18 プログラマー)
        var title = MakeText("DishTitle", root, layer, titleText, new Color(1f, 0.86f, 0.2f), 2491);
        SetTextSize(title, FitSize(titleText, W * 0.9f, H * 0.12f, S / 40f));
        title.transform.localPosition = center + new Vector3(0f, dishSize * 0.62f + H * 0.05f, 0f);
        title.transform.position = new Vector3(title.transform.position.x, title.transform.position.y, nearZ);
        AddWordOutline(title, new Color(0.45f, 0.18f, 0.02f));
        var bonus = MakeText("DishBonus", root, layer, bonusText, Color.white, 2491);
        SetTextSize(bonus, FitSize(bonusText, W * 0.8f, H * 0.13f, S / 60f));
        bonus.transform.localPosition = center + new Vector3(0f, -dishSize * 0.55f - H * 0.075f, 0f);
        bonus.transform.position = new Vector3(bonus.transform.position.x, bonus.transform.position.y, nearZ);
        AddWordOutline(bonus, new Color(0.85f, 0.35f, 0.05f));
        title.transform.localScale = Vector3.zero;
        bonus.transform.localScale = Vector3.zero;

        float hold = Mathf.Max(0.5f, menuDishFxTime);
        const float outTime = 0.4f;       // 文字・光・暗い幕が消える時間
        const float flyOutTime = 0.7f;    // 料理がメモへ飛んでいく時間
        float total = 0.6f + hold + flyOutTime;
        int pi = p == p1 ? 0 : 1;
        Vector3 flyFrom = Vector3.zero;
        bool flyStarted = false;
        for (float time = 0f; time < total; time += Time.deltaTime)
        {
            if (root == null) { p.memoDoneShown = true; yield break; }
            float dt = Time.deltaTime;
            // ボフン(白い光がぱっと広がって消える)
            float ft = time / 0.35f;
            if (flash != null)
            {
                if (ft >= 1f) { Destroy(flash.gameObject); flash = null; }
                else { flash.localScale = Vector3.one * glowUnit * S * Mathf.Lerp(0.2f, 1.1f, Mathf.Sqrt(ft)); flashSr.color = new Color(1f, 1f, 1f, 1f - ft); }
            }
            // けむりのつぶ(広がりながらゆっくりになって消える)
            for (int k = puffs.Count - 1; k >= 0; k--)
            {
                var pf = puffs[k];
                pf.age += dt;
                if (pf.age >= pf.life) { Destroy(pf.tr.gameObject); puffs.RemoveAt(k); continue; }
                pf.vel *= Mathf.Exp(-4f * dt);
                pf.pos += pf.vel * dt;
                float a = pf.age / pf.life;
                pf.tr.localPosition = new Vector3(pf.pos.x, pf.pos.y, frontZ);
                pf.tr.localScale = Vector3.one * glowUnit * pf.size * (0.6f + a * 0.9f);
                var c = pf.sr.color; c.a = 0.95f * (1f - a * a); pf.sr.color = c;
            }

            // 料理: ぽんと大きく出て(1.25倍 → ゆれて 1倍)、最後に小さくなって消える
            float appear = Mathf.Clamp01((time - 0.05f) / 0.55f);
            float pop = appear <= 0f ? 0f : 1f + 0.25f * Mathf.Exp(-5f * appear) * Mathf.Cos(appear * Mathf.PI * 3f) - 0.25f * Mathf.Exp(-5f);
            pop *= Mathf.Clamp01(appear * 5f);
            float flyStart = total - flyOutTime;
            float outK = Mathf.Clamp01((time - flyStart) / outTime);
            float scale = pop;
            // 最後: メモ用紙の料理の絵の所へ、弧をえがいて小さくなりながら飛んでいく
            if (time >= flyStart && dishHolder != null)
            {
                if (!flyStarted) { flyStarted = true; flyFrom = dishHolder.localPosition; }
                float f = Mathf.Clamp01((time - flyStart) / flyOutTime);
                float e = f * f * (3f - 2f * f);
                if (MemoDishTarget(menuPanels[pi], root, out Vector3 to, out float toW))
                {
                    to.z = flyFrom.z;
                    Vector3 mid = Vector3.Lerp(flyFrom, to, 0.5f) + new Vector3(0f, S * 0.12f, 0f);
                    dishHolder.localPosition = Vector3.Lerp(Vector3.Lerp(flyFrom, mid, e), Vector3.Lerp(mid, to, e), e);
                    scale = Mathf.Lerp(1f, toW / Mathf.Max(0.01f, dishSize), e);
                }
                else scale = 1f - e * e;   // メモが無いとき(表示していない)は、その場で小さくなって消える
            }
            if (dishHolder != null) dishHolder.localScale = Vector3.one * dishSize * dishUnit * scale;
            if (spin != null)
            {
                float angle = -time * menuDishFxSpinSpeed;
                // 飛んでいく間に、メモの料理の絵と同じ向き(-25 度。.MenuDone.cs の DishIconSprite)へ回しておく
                if (time >= flyStart) angle = Mathf.LerpAngle(-flyStart * menuDishFxSpinSpeed, -25f, Mathf.Clamp01((time - flyStart) / flyOutTime));
                spin.localRotation = Quaternion.Euler(0f, angle, 0f);
            }
            else if (dishHolder != null) dishHolder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 3f) * 8f);

            // 光のすじ(回る)と、うしろのふんわりした光
            float lightA = Mathf.Clamp01(appear * 2f) * (1f - outK);
            rays.localScale = Vector3.one * dishSize * 1.9f * (0.8f + 0.2f * Mathf.Clamp01(appear * 2f));
            rays.localRotation = Quaternion.Euler(0f, 0f, time * 25f);
            raysSr.color = new Color(1f, 0.88f, 0.35f, 0.75f * lightA);
            glow.localScale = Vector3.one * glowUnit * dishSize * 1.6f * (1f + 0.05f * Mathf.Sin(time * 5f));
            glowSr.color = new Color(1f, 0.95f, 0.6f, 0.8f * lightA);

            // 文字(料理のすぐあとに、ぽんと出る)
            float tt = Mathf.Clamp01((time - 0.25f) / 0.5f), bt = Mathf.Clamp01((time - 0.45f) / 0.5f);
            title.transform.localScale = Vector3.one * PopScale(tt) * (1f - outK * outK);
            bonus.transform.localScale = Vector3.one * PopScale(bt) * (1f - outK * outK);

            darkSr.color = new Color(0f, 0f, 0f, darkMax * (1f - outK));
            yield return null;
        }
        // 着いた: メモを「完成！」の形に変えて、そこにキラキラ
        p.memoDoneShown = true;
        var panel2 = menuPanels[pi];
        if (panel2 != null && panel2.root.gameObject.activeInHierarchy && menuSparkle && MemoDishTarget(panel2, panel2.root, out Vector3 at, out float atW))
            StartCoroutine(MenuIconSparkle(panel2.root, new Vector3(at.x, at.y, 0f), atW * 0.8f, p.layer));
        if (root != null) Destroy(root.gameObject);
    }

    // メモ用紙の料理の絵の所(space の中の位置)と、絵の横はば。メモが無い・出ていなければ false
    // (位置は .MenuDone.cs の LayoutDoneMemo と合わせる: 用紙の上から 43%・横はばは用紙の 80%(高さの枠 40% に収まる大きさ))
    bool MemoDishTarget(MenuPanel panel, Transform space, out Vector3 pos, out float width)
    {
        pos = Vector3.zero; width = 0f;
        if (panel == null || panel.paper == null || !panel.root.gameObject.activeInHierarchy) return false;
        var sr = panel.paper.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return false;
        Bounds b = sr.sprite.bounds;
        Vector3 world = panel.paper.TransformPoint(new Vector3(b.center.x, b.center.y + b.size.y * (0.5f - 0.43f), 0f));
        pos = space.InverseTransformPoint(world);
        float paperW = b.size.x * Mathf.Abs(panel.paper.lossyScale.x) / Mathf.Max(0.0001f, Mathf.Abs(space.lossyScale.x));
        float paperH = b.size.y * Mathf.Abs(panel.paper.lossyScale.y) / Mathf.Max(0.0001f, Mathf.Abs(space.lossyScale.y));
        width = Mathf.Min(paperW * 0.8f, paperH * 0.4f * 2.2f);   // 料理の絵はだいたい横:縦 = 2.2:1
        return true;
    }

    // 0 → 1.3倍 → ゆれて 1倍
    static float PopScale(float t)
    {
        if (t <= 0f) return 0f;
        return Mathf.Max(0f, (1f + 0.3f * Mathf.Exp(-6f * t) * Mathf.Cos(t * Mathf.PI * 3f) - 0.3f * Mathf.Exp(-6f)) * Mathf.Clamp01(t * 5f));
    }

    // 真ん中から外へ広がる光のすじ(16本。外へ向かって消える。白。色は SpriteRenderer で付ける)
    static Sprite GetDishRaySprite()
    {
        if (dishRaySprite != null) return dishRaySprite;
        const int N = 256;
        const int Rays = 16;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float wave = Mathf.Cos(ang * Rays);                       // すじ(1本ごとに太い・細いをくり返す)
                float ray = Mathf.Clamp01((wave - 0.35f) / 0.65f);
                ray = ray * ray * (3f - 2f * ray);
                float fade = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 4f);  // 外へ向かって消える・真ん中は抜く(料理のうしろ)
                px[y * N + x] = new Color(1f, 1f, 1f, ray * fade);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return dishRaySprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
    }
}
