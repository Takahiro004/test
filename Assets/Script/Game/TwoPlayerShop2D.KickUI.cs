using UnityEngine;

// キックのゲージ(画像版)。TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「キック」→ Kick Ui ...
// 自分の画面の左上(2P は右上)に、丸いキックのマークを出す。絵は Assets/Resources/KickUI/ の画像:
//  - KickUI_0   … たまっていないとき(下に敷く)
//  - KickUI_100 … 満タンのとき
//  たまり方: KickUI_100 を下から水面のように切り出して、たまった分だけ見せる(SpriteMask で切り抜く)。たまった所には KickUI_0 を出さない(重なって見えないように)。
//            たまっている所は、たまるほど満タンの明るさに近づく(たまり始めは kickUiFillBrightness の暗さ。重ねる光 kickUiFullShine も割合に合わせて濃くなる)、水面に光の線。
//            満タンでは、KickUI_100 に光(白っぽい黄色。kickUiFullShine)を重ねて、少し明るく光らせる(これが 100%)。商品を入れると、するする上がる(kickUiFillSpeed)
//  満タン:   ぱっと白く光る → 金色の輪が外へ広がって消える → KickUI_100 に変わり、少し大きくなってから戻る。
//            そのあとは後ろがゆっくり光る。下に「Xでキック」(kickLampHint)。音はキックランプと同じ「ピロリン」(kickLampSound)
//  使ったとき(蹴って威力を決めた → ゲージが 0 に戻る): 電球が消えるように、満タンのときと同じ白い光・金色の輪を出し、
//            少し大きくなって戻りながら、色がぱっと消える(KickUI_0 に戻る。前は下へするする減っていた)
//  KickUI_50 は使っていない(ゲージ半分の見た目は、上の切り出しで自動で作る)
//  絵が見つからないとき・kickUiImages が OFF のときは、今までの足のマーク(TwoPlayerShop2D.Kick.cs)とキックランプを出す
public partial class TwoPlayerShop2D
{
    static Sprite kickUiEmptyLoaded, kickUiFullLoaded, kickUiDiscSprite, kickUiRingSprite;
    static bool kickUiLoadTried;

    Sprite KickUiEmptySprite => kickUiEmpty != null ? kickUiEmpty : LoadKickUiSprites() ? kickUiEmptyLoaded : null;
    Sprite KickUiFullSprite => kickUiFull != null ? kickUiFull : LoadKickUiSprites() ? kickUiFullLoaded : null;

    // 画像版のキックのマークを使うか(OFF・絵が無いときは今までの足のマーク)
    bool UseKickUi => kickUiImages && KickUiEmptySprite != null && KickUiFullSprite != null;

    static bool LoadKickUiSprites()
    {
        if (!kickUiLoadTried)
        {
            kickUiLoadTried = true;
            kickUiEmptyLoaded = LoadKickUiSprite("KickUI/KickUI_0");
            kickUiFullLoaded = LoadKickUiSprite("KickUI/KickUI_100");
            if (kickUiEmptyLoaded == null || kickUiFullLoaded == null)
                Debug.LogWarning("キックの画像(Assets/Resources/KickUI/KickUI_0・KickUI_100)が見つからないので、今までの足のマークを出します");
        }
        return kickUiEmptyLoaded != null && kickUiFullLoaded != null;
    }

    // 画像は丸の部分で切り出してある(Sprite Mode: Multiple)ので、切り出した絵を使う。無ければ画像まるごと
    static Sprite LoadKickUiSprite(string path)
    {
        var all = Resources.LoadAll<Sprite>(path);
        if (all != null && all.Length > 0) return all[0];
        var tex = Resources.Load<Texture2D>(path);
        if (tex == null) return null;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    // UpdateKickIcon(TwoPlayerShop2D.Kick.cs)から毎フレーム。frac = たまった割合(0〜1)
    // topLeft = 画面の左上の角 / sx = 角から内側へ向かう向き(1P は 1、右上に出す 2P は -1)/ spot = チュートリアルで暗くしている間
    void UpdateKickUi(Player p, float frac, Vector3 topLeft, float sx, bool spot)
    {
        if (p.kickUiRoot == null) BuildKickUi(p);
        var root = p.kickUiRoot;
        root.gameObject.SetActive(true);
        if (root.gameObject.layer != p.layer) SetLayer(root.gameObject, p.layer);

        float size = Mathf.Max(0.3f, kickUiSize);   // 丸の直径
        float r = size / 2f;
        root.position = topLeft + new Vector3(sx * r, -r, 0f);
        p.kickIconCenter = root.position;   // キックのチュートリアルで明るくする所

        // 表示のたまり具合: たまるときは本当の値へ、するする近づける。減るとき(蹴ってゲージを使った)は、すぐその値にする
        float dt = Time.deltaTime;
        float target = Mathf.Clamp01(frac);
        if (target >= p.kickUiLevel) p.kickUiLevel = Mathf.MoveTowards(p.kickUiLevel, target, Mathf.Max(0.05f, kickUiFillSpeed) * dt);
        else
        {
            // 満タンから使ったら、電球が消えるように: 満タンのときと同じ光と輪を出し、少し大きくなって戻りながら、色がぱっと消える
            if (p.kickUiLevel >= 0.999f) p.kickUiOffTime = 0f;
            p.kickUiLevel = target;
        }
        float lv = p.kickUiLevel;
        bool full = lv >= 0.999f;

        // 満タンになった瞬間
        if (full && p.kickUiFullTime < 0f) { p.kickUiFullTime = 0f; p.kickUiOffTime = -1f; PlayKickLampSound(); }
        if (!full) p.kickUiFullTime = -1f;
        float t = p.kickUiFullTime;
        if (full) p.kickUiFullTime += dt;
        // 光と輪・大きくなる動きの時間: 満タンになってから / 使って消えてから(どちらも 0 から数える。出さないときは -1)
        float et = full ? t : p.kickUiOffTime;
        if (!full && p.kickUiOffTime >= 0f) { p.kickUiOffTime += dt; if (p.kickUiOffTime > 1f) p.kickUiOffTime = -1f; }

        // 並び順(チュートリアルで暗くしている間は、暗い幕(3400)より手前へ)
        int o = spot ? 3401 : 1498;
        p.kickUiAura.sortingOrder = o;
        p.kickUiBase.sortingOrder = o + 1;
        p.kickUiFill.sortingOrder = o + 2;
        p.kickUiShine.sortingOrder = o + 3;
        p.kickUiLine.sortingOrder = o + 4;
        p.kickUiFlash.sortingOrder = o + 5;
        p.kickUiRing.sortingOrder = o + 6;
        p.kickUiRing2.sortingOrder = o + 6;
        p.kickUiHint.GetComponent<MeshRenderer>().sortingOrder = o + 7;
        // 切り抜きは、下に敷く絵・たまった絵・明るい色だけにかける
        // (下に敷く絵は切り抜きの外だけに出す。どちらの絵も中がすけているので、たまった所に両方出すと足が2つ重なって見えた)
        p.kickUiMask.isCustomRangeActive = true;
        p.kickUiMask.backSortingOrder = o;
        p.kickUiMask.frontSortingOrder = o + 3;

        // 満タンになったとき・使ったときは、少し大きくなってから戻る(0.12秒で 1.15 倍 → 0.3秒で 1 倍)
        float pop = et < 0f ? 1f : et < 0.12f ? Mathf.Lerp(1f, 1.15f, et / 0.12f) : et < 0.42f ? Mathf.Lerp(1.15f, 1f, (et - 0.12f) / 0.3f) : 1f;
        SetKickUiSize(p.kickUiBase, size * pop);
        SetKickUiSize(p.kickUiFill, size * pop);
        SetKickUiSize(p.kickUiFlash, size * pop);
        p.kickUiShine.transform.localScale = Vector3.one * (size * pop / p.kickUiShine.sprite.bounds.size.x);

        // 下に敷く絵: 満タンなら KickUI_100、まだなら KickUI_0
        p.kickUiBase.sprite = full ? KickUiFullSprite : KickUiEmptySprite;
        p.kickUiBase.color = Color.white;

        // たまった分(満タンのときは下の絵がもう KickUI_100 なので出さない)
        bool filling = !full && lv > 0.001f;
        p.kickUiFill.enabled = filling;
        // 光らせる明るい色(白っぽい黄色)を重ねる: 満タンで Kick Ui Full Shine(100%)。たまっている途中は、たまった割合に合わせて近づける
        // (たまった所の絵の明るさも、Kick Ui Fill Brightness から 1 へ近づける)
        float shineA = Mathf.Clamp01(kickUiFullShine) * (full ? 1f : lv);
        p.kickUiShine.enabled = (full || filling) && shineA > 0.001f;
        // 満タンのときは切り抜きを使わないので、切り抜きに関係なく出す
        p.kickUiShine.maskInteraction = full ? SpriteMaskInteraction.None : SpriteMaskInteraction.VisibleInsideMask;
        p.kickUiShine.color = new Color(1f, 0.92f, 0.68f, shineA);
        p.kickUiLine.enabled = filling;
        p.kickUiMask.enabled = filling;
        if (filling)
        {
            // 切り抜く四角: 丸の下の端から、たまった高さまで
            float h = size * lv;
            p.kickUiMask.transform.localPosition = new Vector3(0f, -r + h / 2f, 0f);
            p.kickUiMask.transform.localScale = new Vector3(size * 1.1f / GetSquareSprite().bounds.size.x, h / GetSquareSprite().bounds.size.y, 1f);
            // たまっている所の明るさ: たまり始めは Kick Ui Fill Brightness(満タンの絵を暗くする)、たまるほど満タンの明るさ(1)に近づける
            float v = Mathf.Lerp(Mathf.Clamp01(kickUiFillBrightness), 1f, lv);
            p.kickUiFill.color = new Color(v, v, v, 1f);
            // 水面の光の線: 丸の幅(その高さでの弦の長さ)に合わせる。ゆらゆら明るさが変わる
            float y = -r + h;
            float chord = 2f * Mathf.Sqrt(Mathf.Max(0f, r * r - y * y)) * 0.92f;
            p.kickUiLine.transform.localPosition = new Vector3(0f, y, -0.01f);
            Vector2 gs = p.kickUiLine.sprite.bounds.size;
            p.kickUiLine.transform.localScale = new Vector3(Mathf.Max(0.01f, chord) * 1.15f / gs.x, size * 0.07f / gs.y, 1f);
            p.kickUiLine.color = new Color(1f, 1f, 0.85f, 0.85f + 0.15f * Mathf.Sin(Time.time * 10f));
        }

        // 満タンになったとき・使ったときの光: ぱっと白く光って消える(0.35秒)
        float fl = et >= 0f && et < 0.35f ? 1f - et / 0.35f : 0f;
        p.kickUiFlash.enabled = fl > 0f;
        p.kickUiFlash.color = new Color(1f, 0.97f, 0.85f, fl * 0.9f);

        // 金色の輪(絵の中の輪は絵の幅の 0.86): 1本目はマークのふちから広がって消える(0.5秒)、2本目はうすく大きく広がる(0.1秒あとから 0.6秒)
        UpdateKickUiRing(p.kickUiRing, et >= 0f ? et / 0.5f : 2f, size, 1.2f, 1.7f, 1f);
        UpdateKickUiRing(p.kickUiRing2, et >= 0f ? (et - 0.1f) / 0.6f : 2f, size, 1.4f, 2.3f, 0.5f);

        // 満タンの間は、後ろがゆっくり光る
        p.kickUiAura.enabled = full;
        if (full)
        {
            float a = (t < 0.4f ? 1f : 0.55f + 0.25f * Mathf.Sin((t - 0.4f) * 4f)) * Mathf.Clamp01(kickUiGlow);
            p.kickUiAura.color = new Color(1f, 0.45f, 0.15f, a);
            p.kickUiAura.transform.localScale = Vector3.one * (size * 1.9f * pop / p.kickUiAura.sprite.bounds.size.x);
        }

        // 満タンの間は、下に「Xでキック」
        bool hint = full && !string.IsNullOrEmpty(kickLampHint);
        p.kickUiHint.gameObject.SetActive(hint);
        if (hint)
        {
            if (p.kickUiHint.text != kickLampHint) p.kickUiHint.text = kickLampHint;
            SetTextSize(p.kickUiHint, FitSize(kickLampHint, size * 1.5f, size * 0.24f, 0.06f));
            p.kickUiHint.transform.localPosition = new Vector3(0f, -r * 1.12f, -0.02f);
            p.kickUiHint.color = new Color(1f, 0.95f, 0.3f, Mathf.Clamp01(t / 0.25f));
        }
    }

    // 輪: k = 0 → 1 で、直径 size*from → size*to に広がりながら消える。k が 0〜1 の外なら出さない
    static void UpdateKickUiRing(SpriteRenderer ring, float k, float size, float from, float to, float alpha)
    {
        bool on = k >= 0f && k <= 1f;
        ring.enabled = on;
        if (!on) return;
        float e = 1f - (1f - k) * (1f - k);   // はじめ速く、だんだんゆっくり
        ring.transform.localScale = Vector3.one * (size * Mathf.Lerp(from, to, e) / ring.sprite.bounds.size.x);
        ring.color = new Color(1f, 0.82f, 0.35f, alpha * (1f - k));
    }

    // 絵の丸の直径が d になるように大きさをそろえる
    static void SetKickUiSize(SpriteRenderer sr, float d)
    {
        if (sr.sprite == null) return;
        Vector2 s = sr.sprite.bounds.size;
        sr.transform.localScale = new Vector3(d / s.x, d / s.y, 1f);
    }

    // キックのマークを隠す(タイムアップ・チュートリアルの前・画像版を使わないとき)
    void HideKickUi(Player p)
    {
        if (p.kickUiRoot != null) p.kickUiRoot.gameObject.SetActive(false);
    }

    void BuildKickUi(Player p)
    {
        var root = new GameObject($"KickUI_{p.name}").transform;
        root.gameObject.layer = p.layer;
        p.kickUiRoot = root;
        SpriteRenderer Part(string n, Sprite sp)
        {
            var sr = new GameObject(n).AddComponent<SpriteRenderer>();
            sr.gameObject.layer = p.layer;
            sr.transform.SetParent(root, false);
            sr.sprite = sp;
            return sr;
        }
        p.kickUiAura = Part("Aura", GetSoftGlowSprite());
        p.kickUiBase = Part("Base", KickUiEmptySprite);
        p.kickUiBase.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;   // たまった所には出さない
        p.kickUiFill = Part("Fill", KickUiFullSprite);
        p.kickUiFill.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        p.kickUiShine = Part("Shine", GetKickUiDiscSprite());
        p.kickUiShine.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        p.kickUiLine = Part("Line", GetSoftGlowSprite());
        p.kickUiFlash = Part("Flash", GetKickUiDiscSprite());
        p.kickUiRing = Part("Ring", GetKickUiRingSprite());
        p.kickUiRing2 = Part("Ring2", GetKickUiRingSprite());

        var mask = new GameObject("Mask");
        mask.layer = p.layer;
        mask.transform.SetParent(root, false);
        p.kickUiMask = mask.AddComponent<SpriteMask>();
        p.kickUiMask.sprite = GetSquareSprite();

        p.kickUiHint = MakeText("Hint", root, p.layer, kickLampHint, Color.white, 1505);
        p.kickUiHint.fontStyle = FontStyle.Bold;
        p.kickUiHint.anchor = TextAnchor.UpperCenter;
        p.kickUiHint.alignment = TextAlignment.Center;
    }

    // 丸(白。ふちだけ少しぼかす)。たまっている所を明るくする・満タンの瞬間に白く光る のに使う
    static Sprite GetKickUiDiscSprite()
    {
        if (kickUiDiscSprite != null) return kickUiDiscSprite;
        const int N = 128;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // 真ん中は少し薄く、ふちの近くが明るい(光っている感じ)。外の端はぼかす
                float a = Mathf.Clamp01((1f - d) / 0.06f) * Mathf.Lerp(0.75f, 1f, d);
                px[y * N + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return kickUiDiscSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
    }

    // 輪(白)。外側に短い目盛りの線が並ぶ
    static Sprite GetKickUiRingSprite()
    {
        if (kickUiRingSprite != null) return kickUiRingSprite;
        const int N = 256;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[N * N];
        const int ticks = 24;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // 輪(半径 0.86 前後)と、そのまわりのぼんやりした光
                float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.025f);
                float glow = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.09f) * 0.45f;
                // 目盛り(半径 0.91〜0.97)
                float ang = Mathf.Atan2(dy, dx) / (2f * Mathf.PI) * ticks;
                float w = Mathf.Abs(Mathf.Repeat(ang, 1f) - 0.5f) * 2f;   // 1 = 線の真ん中
                float tick = d > 0.91f && d < 0.97f ? Mathf.Clamp01((w - 0.9f) / 0.05f) : 0f;
                float a = Mathf.Max(ring, glow, tick * 0.8f);
                px[y * N + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return kickUiRingSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
    }
}
