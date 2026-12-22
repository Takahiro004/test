using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// キック(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs)
// 棚を操作中(商品を持っていないとき)に LB → 自分のレジ袋の画面の真ん中にゲージ → A で威力を決める
// → 棚の画面の下から相手側の上へ足が飛ぶ → 相手のレジ袋が威力に合わせて揺れる
// ゲージ中にもう一度 LB を押すとやめる
// 足の動き: kickFootExtend が ON(初め)なら、置き場所から相手の側へ足を伸ばし(kickExtendTime 秒。kickFootReachDistance だけ)、
//  (置き場所は kickFootRestPosition。Kick Foot Preview で見える場所)届いた瞬間に相手の袋を揺らし(KickImpact)、kickExtendHold 秒止めて、kickRetractTime 秒で引っ込める。
//  モーション kickFootClip は、kickFootClipFit なら伸ばし切ったときに終わる速さで再生する。OFF なら前のように画面を横切って飛ぶ
// 足の見た目: kickFootModel(3Dモデル)→ kickFootSprite(画像)→ 自動生成の靴 の順に、入っているものを使う(MakeFootVisual)。
//  - 3Dモデルは「つま先が右(+X)・足の裏が下」になるように kickFootModelRotation で回す。大きさは縦横の長いほうが kickFootSize。
//    位置のずれ kickFootModelOffset(足の大きさを1として)。飛ぶ間 kickFootClip を再生できる(速さ kickFootClipSpeed)
//  - 飛ぶ向きに合わせて全体を回す。左へ飛ぶとき(2P)は上下を反転して、足の裏が下のままになるようにする
// キックのため(kickCharge): 袋に商品を入れるたびにたまり、kickChargeItems 個で満タンになったら蹴れる。蹴ったら 0 に戻る(待ち時間 kickCooldown は使わない)。
//  - 自分の画面の左上の足のマーク(kickIconSprite。空なら自動生成の足)がゲージ: 縁取り(kickIconOutlineColor・太さ kickIconOutlineWidth)と
//    半透明の足(kickIconEmptyColor)の上に、たまった分だけ下から、1色(kickIconSingleColor・kickIconFillColor。初め)か
//    色の段階(kickIconGradient。下 = 寒色 → 上 = 暖色)の足を重ねる。
//    満タンになったらゲージを消して、その場所に「X: キック OK」を出す。蹴ったら(0 に戻ったら)ゲージをまた出す
//  - 大きさ kickIconSize・位置のずれ kickIconOffset
//  - kickFootFromFront(初め ON。Kick Foot Extend に関係なく)なら、手前から奥へ蹴る: 蹴られた人の画面の下の、蹴った人の側の角
//    (2P のキックは 1P の画面の右下・1P のキックは 2P の画面の左下。kickFrontCornerPosition)に足が出て、袋の蹴った人の側へ向かって、
//    足の真ん中が袋の高さ kickFrontHitHeight に来るまで斜めに伸ばし、奥へ行くほど kickFrontDepthScale 倍まで小さくする(遠くへ行く見え方)。足の向きは Kick Foot Model Rotation と kickFootFrontRotation
//  - kickOnBagScreen(初め ON)なら、伸ばすキックは棚の画面には出さず、蹴られた人の画面(袋の画面)の、蹴った人の側から出して、相手の袋のふちを蹴る
//  - 伸ばす動き(kickFootExtend)は、Kick Foot Preview と同じ置き場所(kickFootRestPosition)から、相手の側へ横に kickFootReachDistance だけ伸ばして戻す
//  - kickFootPreview を ON にすると、棚の画面の真ん中あたりに 1P 用・2P 用の足を止めて出す(再生中に向き・大きさを変えるとすぐ反映)
public partial class TwoPlayerShop2D
{
    class KickGauge
    {
        public GameObject root;
        public Transform fill;
        public float time, value, offset;
        public float introLeft;        // 「蹴れ！！」を出している残りの秒数(0 になったらゲージが動き始める)
        public TextMesh intro;
    }

    static Sprite footSprite;

    // X: ゲージを出す → (「蹴れ！！」のあと動き始めた)ゲージ中にもう一度 X で威力を決めて蹴る
    void ToggleKick(Player p)
    {
        if (p.kick != null)
        {
            if (p.kick.introLeft <= 0f) LockKick(p);   // 「蹴れ！！」の間は押しても何もしない
            return;
        }
        if (!kickEnabled || !p.inShop || p.held != null || p.kickCooldown > 0f) return;
        if (KickHiddenBeforeTutorial) return;   // キックのチュートリアルの前は蹴れない(TwoPlayerShop2D.BoxEvent.cs)
        if (kickCharge && p.kickChargeCount < Mathf.Max(1, kickChargeItems)) return;   // まだたまっていない
        StartKickGauge(p);
    }

    // 自分のレジ袋の画面の真ん中にゲージを出す(掴み合いと同じ形を1本)
    void StartKickGauge(Player p)
    {
        var k = new KickGauge { offset = Random.value };
        k.root = new GameObject($"KickGauge_{p.name}");
        k.root.layer = p.layer;
        var t = k.root.transform;

        var panel = MakeBagPart("Panel", t, p.layer, new Color(0f, 0f, 0f, 0.6f), 2000, false);
        SetRect(panel, 0f, 0.5f, ClashBarWidth + 1.6f, 3.2f);

        var bar = new GameObject("Gauge").transform;
        bar.SetParent(t);
        bar.gameObject.layer = p.layer;
        bar.position = new Vector3(-ClashBarWidth / 2f, 0f, 0f);   // 細い方が左、最大が右

        MakeGaugeShape(bar, "Frame", -0.12f, ClashBarWidth + 0.24f, ClashBarHeight + 0.24f, new Color(0.9f, 1f, 1f), 2001);
        MakeGaugeShape(bar, "Back", 0f, ClashBarWidth, ClashBarHeight, new Color(0.12f, 0.12f, 0.15f), 2002);
        var mask = new GameObject("Mask");
        mask.layer = p.layer;
        mask.transform.SetParent(bar, false);
        mask.transform.localScale = new Vector3(ClashBarWidth, ClashBarHeight / GetGaugeSprite().bounds.size.y, 1f);
        mask.AddComponent<SpriteMask>().sprite = GetGaugeSprite();
        float perfectW = ClashBarWidth * (1f - kickPerfect);
        MakeGaugeFill(bar, "Perfect", ClashBarWidth - perfectW, perfectW, new Color(1f, 0.85f, 0.2f, 0.6f), 2003);
        k.fill = MakeGaugeFill(bar, "Fill", 0f, 0f, p.color, 2004).transform;

        MakeText("Title", t, p.layer, "キック！ 最大でX", Color.white, 2006).transform.position = new Vector3(0f, 1.4f, 0f);
        // ゲージが動き始める前に、画面の真ん中に大きく「蹴れ！！」(kickIntroTime 秒)
        k.introLeft = Mathf.Max(0f, kickIntroTime);
        if (k.introLeft > 0f && !string.IsNullOrEmpty(kickIntroText))
        {
            k.intro = MakeText("Intro", t, p.layer, kickIntroText, new Color(1f, 0.35f, 0.2f), 2010);
            k.intro.fontStyle = FontStyle.Bold;
            SetTextSize(k.intro, FitSize(kickIntroText, PlayerViewSize().x * 0.8f, PlayerViewSize().y * 0.25f, 0.4f));
            k.intro.transform.position = new Vector3(0f, 0.5f, -0.1f);   // 画面の真ん中(ゲージの上に重ねる)
        }

        // 範囲の横幅に収まるように縮める(真ん中のまま)
        float fit = Mathf.Min(1f, PlayerViewSize().x / (ClashBarWidth + 2f));
        t.localScale = new Vector3(fit, fit, 1f);
        t.position = new Vector3(0f, CameraYOf(p), 0f);   // 画面の真ん中(積み上げ・持ち上げでカメラが上がっても。UpdateKick で毎フレーム合わせる)

        p.kick = k;
        lastEvent = $"{p.name}がキックのかまえ";
    }

    void EndKickGauge(Player p)
    {
        if (p.kick == null) return;
        Destroy(p.kick.root);
        p.kick = null;
    }

    void UpdateKick(Player p)
    {
        if (p.kickCooldown > 0f) p.kickCooldown -= Time.deltaTime;
        UpdateKickLabel(p);

        // 棚から離れたら(商品を掴んだなど)ゲージを消す
        if (p.kick != null && (!p.inShop || p.held != null)) EndKickGauge(p);
        if (p.kick == null) return;

        var k = p.kick;
        k.root.transform.position = new Vector3(0f, CameraYOf(p), 0f);   // いつも画面の真ん中(カメラが上がっても)
        if (k.introLeft > 0f)
        {
            // 「蹴れ！！」の間は、ゲージは 0 のまま動かない。文字はぽんと出て、少しふるえる
            float shown = Mathf.Max(0.01f, kickIntroTime) - k.introLeft;
            k.introLeft -= Time.deltaTime;
            if (k.intro != null)
            {
                float pop = shown < 0.2f ? Mathf.Lerp(1.6f, 1f, shown / 0.2f) : 1f;
                k.intro.transform.localScale = Vector3.one * pop;
                k.intro.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(shown * 40f) * 3f);
                if (k.introLeft <= 0f) Destroy(k.intro.gameObject);
            }
            SetGaugeFill(k.fill, 0f, 0f);
            return;
        }
        k.time += Time.deltaTime;
        k.value = Mathf.PingPong((k.time + k.offset) * kickGaugeSpeed * 2f, 1f);
        SetGaugeFill(k.fill, 0f, ClashBarWidth * k.value);
    }

    // Aで威力を決めて、足を飛ばす
    void LockKick(Player p)
    {
        float power = p.kick.value;
        EndKickGauge(p);
        if (kickCharge) p.kickChargeCount = 0;   // ためた分を使い切る(待ち時間は使わない)
        else p.kickCooldown = kickCooldown;

        int score = Mathf.RoundToInt(power * 100);
        bool perfect = power >= kickPerfect;
        StartCoroutine(Popup(p.layer, new Vector2(0f, 0.5f + CameraYOf(p)), perfect ? $"パーフェクト！！ {score}" : $"キック {score}",
            perfect ? new Color(1f, 0.85f, 0.2f) : Color.white, 0.12f));

        // 段ボールイベントの間は -1(足が届いても揺らさない。2人とも届いたら BoxEvent.cs がまとめて揺らす)
        float boost = BoxEventKick(p) ? -1f : 1f;
        var target = p == p1 ? p2 : p1;
        StartCoroutine(FlyFoot(p, target, power, boost));
        lastEvent = $"{p.name}のキック 威力 {score}" + (perfect ? " パーフェクト！！" : "");
        Debug.Log($"[Shop2D] {lastEvent}");
    }

    // 自分の画面に「X: キック」/「キック あと○秒」を出す(キックのためが ON なら、足のマークのゲージと、満タンのときだけ右に「X: キック OK」)
    void UpdateKickLabel(Player p)
    {
        if (!kickEnabled)
        {
            if (p.kickLabel != null) p.kickLabel.gameObject.SetActive(false);
            if (p.kickIcon != null) p.kickIcon.gameObject.SetActive(false);
            return;
        }
        if (p.kickLabel == null)
            p.kickLabel = MakeText($"KickLabel_{p.name}", null, p.layer, "", Color.white, 1500);
        if (kickCharge) { UpdateKickIcon(p); return; }
        if (p.kickIcon != null) p.kickIcon.gameObject.SetActive(false);
        p.kickLabel.gameObject.SetActive(p.kick == null);
        // 1P/2Pの画面の範囲の左上
        Vector2 view = PlayerViewSize();
        SetTextSize(p.kickLabel, HudTextSize);
        p.kickLabel.anchor = TextAnchor.UpperLeft;
        p.kickLabel.alignment = TextAlignment.Left;
        p.kickLabel.transform.position = new Vector3(-view.x / 2f + 0.3f, view.y / 2f - 0.3f + CameraYOf(p), 0f);   // 画面の左上(カメラが上がっても同じ所)
        p.kickLabel.text = p.kickCooldown > 0f ? $"キック あと{Mathf.CeilToInt(p.kickCooldown)}秒" : "X: キック OK";
        p.kickLabel.color = p.kickCooldown > 0f ? new Color(1f, 1f, 1f, 0.5f) : new Color(1f, 0.95f, 0.3f);
    }

    // 足のマークのゲージ(左上)。縁取り(kickIconOutlineColor)・半透明の足(kickIconEmptyColor)の上に、
    // たまった分だけ下から、色が下 = 寒色 → 上 = 暖色(kickIconGradient)の足を重ねる。
    // 満タンになったらゲージを消して「X: キック OK」を出す。蹴ったら(0 に戻ったら)ゲージをまた出す
    void UpdateKickIcon(Player p)
    {
        int need = Mathf.Max(1, kickChargeItems);
        int have = Mathf.Clamp(p.kickChargeCount, 0, need);
        bool full = have >= need;
        Vector2 view = PlayerViewSize();
        // 1P は画面の左上、2P は右上(kickIconRightFor2P)。カメラが上がっても同じ所
        bool right = p == p2 && kickIconRightFor2P;
        float sx = right ? -1f : 1f;   // 角から内側へ向かう向き
        Vector3 topLeft = new Vector3(right ? view.x / 2f - 0.3f - kickIconOffset.x : -view.x / 2f + 0.3f + kickIconOffset.x,
                                      view.y / 2f - 0.3f + kickIconOffset.y + CameraYOf(p), 0f);

        // キックのチュートリアル(段ボールイベント)の前は、キックの表示を出さない(TwoPlayerShop2D.BoxEvent.cs)
        if (KickHiddenBeforeTutorial)
        {
            UpdateKickLamp(p, false, topLeft, sx);
            p.kickLabel.gameObject.SetActive(false);
            if (p.kickIcon != null) p.kickIcon.gameObject.SetActive(false);
            HideKickUi(p);
            return;
        }
        bool spot = BoxSpotlightOn(p);   // チュートリアルで、まわりを暗くしてキックの表示だけ明るくしている

        // 画像のキックのマーク(TwoPlayerShop2D.KickUI.cs)。満タンの表示もこちらでするので、キックランプ・足のマークは出さない
        if (UseKickUi)
        {
            UpdateKickLamp(p, false, topLeft, sx);
            p.kickLabel.gameObject.SetActive(false);
            if (p.kickIcon != null) p.kickIcon.gameObject.SetActive(false);
            UpdateKickUi(p, (float)have / need, topLeft, sx, spot);
            return;
        }
        HideKickUi(p);

        // 満タンになったら、目立つキックランプを出す(TwoPlayerShop2D.KickLamp.cs)
        UpdateKickLamp(p, full && p.kick == null, topLeft, sx, spot);

        // 満タン: ゲージを消して文字だけ(キックランプを出すときは、文字はランプの中に出すので消す)
        p.kickLabel.gameObject.SetActive(full && p.kick == null && !kickLamp);
        if (full)
        {
            if (p.kickIcon != null) p.kickIcon.gameObject.SetActive(false);
            SetTextSize(p.kickLabel, HudTextSize);
            p.kickLabel.anchor = right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            p.kickLabel.alignment = right ? TextAlignment.Right : TextAlignment.Left;
            p.kickLabel.text = "X: キック OK";
            p.kickLabel.color = new Color(1f, 0.95f, 0.3f);
            p.kickLabel.transform.position = topLeft;
            return;
        }

        var look = GetKickIconLook(kickIconSprite != null ? kickIconSprite : GetFootSprite());
        if (look == null) return;
        if (p.kickIcon == null)
        {
            p.kickIcon = new GameObject($"KickIcon_{p.name}").transform;
            p.kickIcon.gameObject.layer = p.layer;
            p.kickIconOutline = MakeIconPart("Outline", p.kickIcon, p.layer, 1499);
            p.kickIconBack = MakeIconPart("Back", p.kickIcon, p.layer, 1500);
            p.kickIconFill = MakeIconPart("Fill", p.kickIcon, p.layer, 1501);
        }
        p.kickIcon.gameObject.SetActive(true);
        if (p.kickIcon.gameObject.layer != p.layer) SetLayer(p.kickIcon.gameObject, p.layer);

        // 大きさ: 足の縦が kickIconSize(絵は足の縦が 1 になるように作ってある)。足の下の真ん中を基準に置く
        float hgt = Mathf.Max(0.05f, kickIconSize);
        p.kickIcon.position = topLeft + new Vector3(sx * look.aspect * hgt / 2f, -hgt, 0f);
        p.kickIconCenter = p.kickIcon.position + new Vector3(0f, hgt / 2f, 0f);   // 足のマークの真ん中(チュートリアルで明るくする所)
        // チュートリアルで暗くしている間は、暗い幕(3400)より手前に描く
        p.kickIconOutline.sortingOrder = spot ? 3401 : 1499;
        p.kickIconBack.sortingOrder = spot ? 3402 : 1500;
        p.kickIconFill.sortingOrder = spot ? 3403 : 1501;
        p.kickIcon.localScale = new Vector3(hgt, hgt, 1f);

        p.kickIconOutline.sprite = look.outline;
        p.kickIconOutline.color = kickIconOutlineColor;
        p.kickIconBack.sprite = look.back;
        p.kickIconBack.color = kickIconEmptyColor;
        float frac = (float)have / need;
        p.kickIconFill.enabled = frac > 0f;
        if (frac > 0f) p.kickIconFill.sprite = look.FillPart(frac);
        p.kickIconFill.color = Color.white;   // 色は絵に入っている(下 = 寒色 → 上 = 暖色)
    }

    static SpriteRenderer MakeIconPart(string objName, Transform parent, int layer, int order)
    {
        var go = new GameObject(objName);
        go.layer = layer;
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = order;
        return sr;
    }

    // 足のマークの絵(縁取り・半透明の足・色の付いた足)。元の絵・色の段階・縁取りの太さが変わったら作り直す
    class KickIconLook
    {
        public Sprite outline, back;
        public Texture2D fillTex;
        public int pad, footH, W, H;
        public float aspect;   // 足の 横 ÷ 縦
        readonly Dictionary<int, Sprite> parts = new Dictionary<int, Sprite>();

        // 下から frac(0〜1)の高さまでを切り出した、色の付いた足(ピボットは足の下の真ん中)
        public Sprite FillPart(float frac)
        {
            int step = Mathf.Clamp(Mathf.RoundToInt(frac * 100f), 1, 100);
            if (parts.TryGetValue(step, out var s) && s != null) return s;
            float h = pad + footH * step / 100f;
            s = Sprite.Create(fillTex, new Rect(0, 0, W, h), new Vector2(0.5f, pad / h), footH);
            parts[step] = s;
            return s;
        }
    }
    KickIconLook kickIconLook;
    string kickIconLookKey;

    KickIconLook GetKickIconLook(Sprite src)
    {
        var sb = new System.Text.StringBuilder($"{src.GetInstanceID()}_{kickIconOutlineWidth:0.###}_{kickIconSingleColor}_{kickIconFillColor}");
        if (kickIconGradient != null)
        {
            foreach (var c in kickIconGradient.colorKeys) sb.Append($"_{c.color}{c.time:0.##}");
            foreach (var a in kickIconGradient.alphaKeys) sb.Append($"_{a.alpha:0.##}{a.time:0.##}");
        }
        string key = sb.ToString();
        if (kickIconLook != null && key == kickIconLookKey) return kickIconLook;
        kickIconLookKey = key;

        var px = ReadSpritePixels(src, 128, out int w, out int h, out float _);
        // 足の形(色の付いた所)の、上と下の端を探す(色の段階を足の下から上に合わせるため)
        int minY = h, maxY = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[y * w + x].a > 60) { minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
        if (maxY < 0) { kickIconLook = null; return null; }
        int footH = maxY - minY + 1;
        int o = Mathf.Clamp(Mathf.RoundToInt(footH * Mathf.Max(0f, kickIconOutlineWidth)), 0, 20);   // 縁取りの太さ(ピクセル)
        int W = w + o * 2, H = footH + o * 2;
        var mask = new float[W * H];
        for (int y = 0; y < footH; y++)
            for (int x = 0; x < w; x++)
                mask[(y + o) * W + x + o] = px[(y + minY) * w + x].a / 255f;
        var grown = o > 0 ? MaxFilter(mask, W, H, o) : mask;

        var outPx = new Color32[W * H];
        var backPx = new Color32[W * H];
        var fillPx = new Color32[W * H];
        var grad = kickIconGradient ?? DefaultKickGradient();
        for (int y = 0; y < H; y++)
        {
            // 1色(kickIconSingleColor)か、色の段階(足の下 0 → 上 1)
            Color g = kickIconSingleColor ? kickIconFillColor : grad.Evaluate(Mathf.Clamp01((y - o) / (float)Mathf.Max(1, footH - 1)));
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                byte m = (byte)(Mathf.Clamp01(mask[i]) * 255f);
                byte ring = (byte)(Mathf.Clamp01(grown[i] - mask[i]) * 255f);   // 縁取りは、足のまわりだけ(半透明の足の下から透けないように)
                outPx[i] = new Color32(255, 255, 255, ring);
                backPx[i] = new Color32(255, 255, 255, m);
                fillPx[i] = new Color32((byte)(g.r * 255f), (byte)(g.g * 255f), (byte)(g.b * 255f), m);
            }
        }
        Texture2D Make(Color32[] data)
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(data);
            t.Apply();
            return t;
        }
        var pivot = new Vector2(0.5f, o / (float)H);   // 足の下の真ん中
        kickIconLook = new KickIconLook
        {
            outline = Sprite.Create(Make(outPx), new Rect(0, 0, W, H), pivot, footH),
            back = Sprite.Create(Make(backPx), new Rect(0, 0, W, H), pivot, footH),
            fillTex = Make(fillPx),
            pad = o, footH = footH, W = W, H = H,
            aspect = w / (float)footH,
        };
        return kickIconLook;
    }

    // 下 = 寒色(青) → 緑 → 黄 → オレンジ → 上 = 暖色(赤)
    static Gradient DefaultKickGradient()
    {
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.15f, 0.35f, 1f), 0f),
                new GradientColorKey(new Color(0.1f, 0.8f, 0.9f), 0.25f),
                new GradientColorKey(new Color(0.2f, 0.85f, 0.2f), 0.45f),
                new GradientColorKey(new Color(1f, 0.9f, 0.1f), 0.65f),
                new GradientColorKey(new Color(1f, 0.5f, 0.05f), 0.82f),
                new GradientColorKey(new Color(0.95f, 0.1f, 0.1f), 1f),
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    // 棚の画面の下(自分の側)から、相手側の上へ足が飛んでいく。着いたら相手のレジ袋を揺らす
    IEnumerator FlyFoot(Player from, Player target, float power, float boost = 1f)
    {
        Vector2 view = ShopViewSize();
        float side = from == p1 ? -1f : 1f;   // 1P は左から右上へ、2P は右から左上へ
        Vector2 start = new Vector2(side * view.x * 0.25f, -view.y / 2f - 1.5f);
        Vector2 end = new Vector2(-side * (view.x / 2f + 1.5f), view.y / 2f + 1.5f);
        Vector2 dir = (end - start).normalized;

        if (kickFootFromFront)
        {
            // 手前から奥へ蹴る: 蹴られた人の画面の下の、蹴った人の側の角から、袋へ向かって足を斜めに伸ばし、奥へ行くほど少し小さくする(遠くへ行く見え方)。
            // 届いたら袋を揺らし、少し止めて、角へ引っ込める。蹴った人が右(2P)なら、足を左右反転する
            int fl = kickOnBagScreen ? target.layer : layerShop;
            float kSide = from == p1 ? -1f : 1f;   // 蹴った人の側(1P は左・2P は右)
            Vector3 fStart = FootFrontRestPosition(from == p1);
            float fTime = Mathf.Max(0.05f, kickExtendTime);
            float fSpeed = kickFootClip != null && kickFootClipFit ? kickFootClip.length / fTime : -1f;
            var fLeg = MakeFootVisual($"Foot_{from.name}", from.color, new Vector2(-kSide, 0f), true, out var fGraph, fSpeed, fl, true);
            fStart.z = FootFrontZ(fLeg);   // 足を全部、机・商品の3Dモデルより手前(カメラ側)に置く
            fLeg.transform.position = fStart;
            float far = Mathf.Clamp(kickFrontDepthScale, 0.1f, 2f);
            // どこまで上げるか: 足の真ん中(Kick Foot Model Offset で合わせた点)が、袋の高さの kickFrontHitHeight の所に来るまで。
            // (前は足の先の高さで決めていたが、足が大きいと最初から届いていることになり、画面の下から上がってこなかった)
            float hitY = (kickOnBagScreen ? BagFloorY + bagHeight * Mathf.Clamp01(kickFrontHitHeight) : 0f) + (kickOnBagScreen ? CameraFollowY : 0f);
            // 横は、袋の真ん中から蹴った人の側へ、袋の幅の 1/4 の所(袋の手前側のふちのあたり)
            float hitX = (kickOnBagScreen ? BagHitX : 0f) + kSide * (kickOnBagScreen ? BagHitWidth : 2f) * 0.25f;
            Vector2 nudge = FootScreenOffset(from == p1);   // 画面ごとの微調整(出る場所も届く場所も一緒にずらす)
            hitX += nudge.x;
            hitY += nudge.y;
            Vector3 fReach = new Vector3(hitX, Mathf.Max(fStart.y, hitY), fStart.z);
            for (float time = 0f; time < fTime; time += Time.deltaTime)
            {
                float k = 1f - (1f - time / fTime) * (1f - time / fTime);   // 最初は速く、届くところでゆっくり
                fLeg.transform.position = Vector3.Lerp(fStart, fReach, k);
                fLeg.transform.localScale = Vector3.one * Mathf.Lerp(1f, far, k);
                yield return null;
            }
            fLeg.transform.position = fReach;
            fLeg.transform.localScale = Vector3.one * far;
            KickImpact(from, target, power, boost);
            for (float time = 0f; time < kickExtendHold; time += Time.deltaTime) yield return null;
            float fBack = Mathf.Max(0.05f, kickRetractTime);
            for (float time = 0f; time < fBack; time += Time.deltaTime)
            {
                float k = (time / fBack) * (time / fBack);
                fLeg.transform.position = Vector3.Lerp(fReach, fStart, k);
                fLeg.transform.localScale = Vector3.one * Mathf.Lerp(far, 1f, k);
                yield return null;
            }
            if (fGraph.IsValid()) fGraph.Destroy();
            Destroy(fLeg);
            yield break;
        }

        if (kickFootExtend)
        {
            // 伸ばす動き: Kick Foot Preview と同じ置き場所(FootRestPosition)から、相手の側へ横に足をぐっと伸ばし(キックのモーションも一緒に)、
            // 届いたら少し止めて、元の置き場所へ引っ込める
            // kickOnBagScreen なら、棚の画面ではなく、蹴られた人の画面(袋の画面)に出して、相手の袋を蹴る
            bool onBag = kickOnBagScreen;
            int legLayer = onBag ? target.layer : layerShop;
            start = FootRestPosition(from == p1);
            float extendTime = Mathf.Max(0.05f, kickExtendTime);
            float clipSpeed = kickFootClip != null && kickFootClipFit ? kickFootClip.length / extendTime : -1f;   // 伸ばし切ったときにモーションも終わる速さ
            var leg = MakeFootVisual($"Foot_{from.name}", from.color, dir, true, out var legGraph, clipSpeed, legLayer);
            leg.transform.position = start;
            // 相手の側(1P は右・2P は左)へ、まっすぐ横に伸ばす。足の向き(dir)は Preview で合わせたまま。
            // kickFootReachToEdge なら、足の先(相手の側のはし)が、相手の側の画面のふち(袋の画面なら、袋の近いほうのふち)にちょうど届く長さ
            float toward = from == p1 ? 1f : -1f;
            float distance = Mathf.Max(0f, kickFootReachDistance);
            if (kickFootReachToEdge)
            {
                var rs = leg.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    float tip = toward > 0f ? b.max.x : b.min.x;   // 足の先
                    float edge = onBag ? BagHitX - toward * BagHitWidth / 2f   // 袋の、足が来る側のふち
                                       : toward * view.x / 2f;                 // 相手の側の画面のふち
                    distance = Mathf.Max(0f, (edge - tip) * toward);
                }
            }
            Vector2 reach = start + new Vector2(toward, 0f) * distance;
            for (float time = 0f; time < extendTime; time += Time.deltaTime)
            {
                float k = time / extendTime;
                leg.transform.position = Vector2.Lerp(start, reach, 1f - (1f - k) * (1f - k));   // 最初は速く、届くところでゆっくり
                yield return null;
            }
            leg.transform.position = reach;
            KickImpact(from, target, power, boost);   // 届いた瞬間に相手の袋を揺らす
            for (float time = 0f; time < kickExtendHold; time += Time.deltaTime) yield return null;
            float backTime = Mathf.Max(0.05f, kickRetractTime);
            for (float time = 0f; time < backTime; time += Time.deltaTime)
            {
                float k = time / backTime;
                leg.transform.position = Vector2.Lerp(reach, start, k * k);   // ゆっくり戻り始めて、すっと引っ込む
                yield return null;
            }
            if (legGraph.IsValid()) legGraph.Destroy();
            Destroy(leg);
            yield break;
        }

        var foot = MakeFootVisual($"Foot_{from.name}", from.color, dir, true, out var footGraph);

        for (float time = 0f; time < kickFlightTime; time += Time.deltaTime)
        {
            foot.transform.position = Vector2.Lerp(start, end, time / Mathf.Max(0.01f, kickFlightTime));
            yield return null;
        }
        if (footGraph.IsValid()) footGraph.Destroy();
        Destroy(foot);
        KickImpact(from, target, power, boost);
    }

    // 足が届いた: 相手のレジ袋と画面を揺らす(蹴った人も少し)
    void KickImpact(Player from, Player target, float power, float boost = 1f)
    {
        // 蹴った向き: 1Pが蹴ると右へ、2Pが蹴ると左へ
        if (boost < 0f) { BoxEventFootLanded(from); return; }   // 段ボールイベントのキック: ここでは揺らさない(TwoPlayerShop2D.BoxEvent.cs)
        float toTarget = from == p1 ? 1f : -1f;
        // 蹴る強さ(kickStrength)を、袋と画面の揺れの全部にかける
        power *= Mathf.Max(0f, kickStrength) * Mathf.Max(0f, boost);   // boost: 段ボールイベントのキックは強め

        // レジ袋は「蹴られた」揺れ方: 蹴られた向きへぐっと押されて、揺れながら戻る
        if (kickShakeBag) ShakeBag(target, toTarget, power, true);
        // 同じ机なので、蹴った人のレジ袋も少し揺れる
        if (kickShakeBag && kickShakeSelf && kickSelfShake > 0f) ShakeBag(from, toTarget, power * kickSelfShake, false);

        // 画面も揺らす(棚の画面は揺らさない)
        //  蹴られた人の画面: 蹴られた向きへドンと押されて、ガタガタ揺れながら戻る
        //  蹴った人の画面: 相手の側へグッと踏み込んで、すっと戻る(蹴った動き)
        if (kickShakeScreen) ShakeScreen(target, toTarget, power, false);
        if (kickShakeScreen && kickShakeSelf && kickSelfShake > 0f) ShakeScreen(from, toTarget, power * kickSelfShake, true);
        lastEvent = $"{target.name}のレジ袋が揺れた(威力 {Mathf.RoundToInt(power * 100)})";
    }

    void ShakeBag(Player target, float direction, float power, bool kicked)
    {
        if (target.bag == null || target.bag.body == null) return;
        if (liftStarted) return;   // タイムアップで袋を持ち上げ始めたら、飛んでいる途中の足が届いても揺らさない(TwoPlayerShop2D.Lift.cs)
        if (target.shakeRoutine != null) StopCoroutine(target.shakeRoutine);
        target.shakeRoutine = StartCoroutine(ShakeBagRoutine(target, direction, power));
        if (kicked)
            StartCoroutine(Popup(target.layer, new Vector2(bagX, BagFloorY + bagHeight + 1.4f), "キックされた！", new Color(1f, 0.4f, 0.3f), 0.1f));
    }

    // プレイヤーの画面(カメラ)を、direction(+1 右 / -1 左)へ押されたように揺らす
    void ShakeScreen(Player p, float direction, float power, bool kicker)
    {
        if (kickScreenShake <= 0f || p.screen < 0 || p.screen >= switcher.screens.Length) return;
        var cam = switcher.screens[p.screen].camera;
        if (cam == null) return;
        if (!p.hasCameraBase) { p.cameraBase = cam.transform.position; p.hasCameraBase = true; }
        if (p.screenShakeRoutine != null) StopCoroutine(p.screenShakeRoutine);
        p.screenShakeRoutine = StartCoroutine(ShakeScreenRoutine(p, cam, direction, power, kicker));
    }

    IEnumerator ShakeScreenRoutine(Player p, Camera cam, float direction, float power, bool kicker)
    {
        float amplitude = kickScreenShake * power;
        float duration = Mathf.Max(0.01f, kickScreenShakeTime);
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            float t = time / duration;
            float shift;
            if (kicker)
            {
                // 蹴った動き: すばやく相手の側へ踏み込み(最初の2割)、ゆっくり戻る。行き来はしない
                float push = t < 0.2f ? Mathf.Sin(t / 0.2f * Mathf.PI / 2f) : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.8f);
                shift = direction * amplitude * push;
            }
            else
            {
                // 蹴られた動き: いきなり押されて、ガタガタ行き来しながら小さくなる
                float fade = (1f - t) * (1f - t);
                shift = direction * amplitude * 1.3f * fade * Mathf.Sin(t * Mathf.PI * 7f);
            }
            // 画面の中身を右へずらす = カメラを左へ動かす
            // 高さは今のカメラの高さ(持ち上げ・積み上げで上がった分。TwoPlayerShop2D.StackCamera.cs)
            cam.transform.position = new Vector3(p.cameraBase.x - shift, CameraYOf(p), p.cameraBase.z);
            yield return null;
        }
        cam.transform.position = new Vector3(p.cameraBase.x, CameraYOf(p), p.cameraBase.z);
        p.screenShakeRoutine = null;
    }

    // レジ袋を左右に揺らす。威力が大きいほど大きく揺れる。中の商品は袋に押されて動く(こぼれたら消える)
    IEnumerator ShakeBagRoutine(Player target, float direction, float power)
    {
        var body = target.bag.body;
        foreach (var go in target.inBag)   // 袋の中で止まっている商品を起こす
        {
            var rb = go != null ? go.GetComponent<Rigidbody2D>() : null;
            if (rb != null) rb.WakeUp();
        }

        float amplitude = kickShakeMax * power;
        float up = kickShakeUp * power;
        for (float time = 0f; time < kickShakeTime; time += Time.fixedDeltaTime)
        {
            float fade = 1f - time / Mathf.Max(0.01f, kickShakeTime);
            float wave = time * kickShakeFrequency * Mathf.PI * 2f;
            float x = direction * amplitude * fade * Mathf.Sin(wave);     // 左右(最初は蹴られた向きへ)
            float y = up * fade * Mathf.Abs(Mathf.Sin(wave));             // 上に跳ねる
            body.MovePosition(new Vector2(x, y));
            yield return new WaitForFixedUpdate();
        }
        body.MovePosition(Vector2.zero);
        target.shakeRoutine = null;
    }

    // 文字を出して、上へ浮かびながら消える
    IEnumerator Popup(int layer, Vector2 pos, string text, Color color, float size)
    {
        var label = MakeText("Popup", null, layer, text, color, 2010);
        SetTextSize(label, size * Mathf.Max(0.1f, textScale));
        for (float time = 0f; time < 1f; time += Time.deltaTime)
        {
            label.transform.position = new Vector3(pos.x, pos.y + time, 0f);
            label.color = new Color(color.r, color.g, color.b, 1f - time);
            yield return null;
        }
        Destroy(label.gameObject);
    }

    // 足の見た目を作る(3Dモデル → 画像 → 自動生成の靴)。dir = 飛ぶ向き。play なら kickFootClip を再生する(graph を返す。止めたら Destroy する)
    GameObject MakeFootVisual(string objName, Color playerColor, Vector2 dir, bool play, out PlayableGraph graph, float clipSpeed = -1f, int layer = -1, bool front = false)
    {
        graph = default;
        if (layer < 0) layer = layerShop;
        bool leftward = !front && dir.x < 0f;   // 横から飛ぶとき: 左へ飛ぶなら上下反転
        bool mirrorX = front && dir.x < 0f;     // 手前から蹴るとき: 右の角から出る(左へ蹴る)なら左右反転
        var foot = new GameObject(objName);
        foot.layer = layer;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + kickFootRotation;

        if (kickFootModel != null)
        {
            // 入れ物: foot(飛ぶ向きに回す)→ Flip(左へ飛ぶときは上下反転)→ Model
            var flip = new GameObject("Flip").transform;
            flip.SetParent(foot.transform, false);
            var model = Instantiate(kickFootModel, flip);
            model.name = "Model";
            Quaternion prefabRotation = kickFootModel.transform.localRotation;
            Vector3 prefabScale = kickFootModel.transform.localScale;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(kickFootModelRotation) * prefabRotation;
            model.transform.localScale = prefabScale;
            foreach (var col in model.GetComponentsInChildren<Collider>()) col.enabled = false;   // 当たり判定は使わない
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) Debug.LogWarning($"[Shop2D] 足の3Dモデル {kickFootModel.name} に見た目(Renderer)がありません");
            else
            {
                // まだ回していない(foot が原点・回転なし)うちに大きさを測って、縦横の長いほうを kickFootSize にする
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float size = Mathf.Max(0.01f, kickFootSize);
                float k = size / Mathf.Max(b.size.x, b.size.y, 0.01f);
                model.transform.localScale = prefabScale * k;
                // 真ん中を foot の位置に合わせて、kickFootModelOffset だけずらす
                Vector3 c = b.center * k;
                model.transform.localPosition = new Vector3(kickFootModelOffset.x * size - c.x, kickFootModelOffset.y * size - c.y, -c.z);
                UseSpriteOrder(renderers);   // 絵と同じ sortingOrder の順で描く(TwoPlayerShop2D.Products.cs)
                foreach (var r in renderers) r.sortingOrder = FootOrder(layer);
            }
            SetLayer(model, layer);
            if (leftward) flip.localScale = new Vector3(1f, -1f, 1f);   // 左へ飛ぶときに足が逆さにならないように
            if (mirrorX) flip.localScale = new Vector3(-1f, 1f, 1f);    // 右の角から蹴るときは左右反転
            if (play && kickFootClip != null)
            {
                var animator = model.GetComponentInChildren<Animator>();
                if (animator == null) animator = model.AddComponent<Animator>();
                var playable = AnimationPlayableUtilities.PlayClip(animator, kickFootClip, out graph);
                playable.SetSpeed(Mathf.Max(0.01f, clipSpeed > 0f ? clipSpeed : kickFootClipSpeed));
            }
        }
        else
        {
            var sr = foot.AddComponent<SpriteRenderer>();
            sr.sprite = kickFootSprite != null ? kickFootSprite : GetFootSprite();
            sr.color = kickFootSprite != null ? Color.white : playerColor;
            sr.sortingOrder = FootOrder(layer);
            sr.flipY = leftward;      // 左へ飛ぶときに靴が逆さにならないように
            sr.flipX = mirrorX;
            Vector2 size = sr.sprite.bounds.size;
            float scale = kickFootSize / Mathf.Max(size.x, size.y, 0.01f);
            foot.transform.localScale = new Vector3(scale, scale, 1f);
        }
        // 手前から蹴る(front)ときは、飛ぶ向きでは回さず、Kick Foot Front Rotation だけ回す(足の向きは Kick Foot Model Rotation で合わせる)
        foot.transform.rotation = front ? Quaternion.Euler(kickFootFrontRotation) : Quaternion.Euler(0f, 0f, angle);
        return foot;
    }

    // 足の描く順番: 棚の画面は 1500(商品とカーソルより手前、掴み合いのゲージより奥)。
    // 袋の画面は 5000(一番手前。袋・商品・献立の帯・文字・結果発表(3000〜)より手前。2026-11-24 プログラマー)
    int FootOrder(int layer) => layer == layerShop ? 1500 : 5000;

    // ---------- 足の見え方の確認(kickFootPreview) ----------
    // 棚の画面の左に 1P 用(右上へ飛ぶ向き)・右に 2P 用(左上へ飛ぶ向き)の足を止めて出す。設定を変えたら作り直す
    GameObject footPreview1, footPreview2;
    bool footPreviewOnBag, footPreviewFront;
    float footPreviewZ1, footPreviewZ2;

    // 足の奥行きの置き場所: 足のいちばん奥が z = -0.1 になる z(足の今の位置 z からの値ではなく、置く z)。
    // 机や商品の3Dモデルは z = 0 より奥にあり、奥行きの重なりで足の奥半分が隠れていた(献立の帯の後ろに隠れたように見えた)ため、足を全部手前に出す。
    // カメラは z = -10(近くは -9.7 まで映る)なので、足の奥行きが 9.6 より長いと手前が少し切れる
    static float FootFrontZ(GameObject foot)
    {
        var rs = foot.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0f;
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        float pz = foot.transform.position.z;
        float z = pz - b.max.z - 0.1f;                        // いちばん奥を -0.1 へ
        return Mathf.Max(z, pz - 9.6f - b.min.z);             // ただし、いちばん手前がカメラに切られない所まで
    }
    Vector3 footPreviewFrontRotation;

    // 足の位置の、画面ごとの微調整(ゲームの長さ)。1P のキックは 2P の画面に出るので kickFootOffsetOnP2Screen、2P のキックは kickFootOffsetOnP1Screen
    Vector2 FootScreenOffset(bool kickerIsP1) => kickerIsP1 ? kickFootOffsetOnP2Screen : kickFootOffsetOnP1Screen;

    // 手前から蹴るときの足の置き場所: 蹴られた人の画面の下の、蹴った人の側の角(2P のキックは右下・1P のキックは左下)。
    // kickFrontCornerPosition: X = 画面の真ん中から蹴った人の側へ・Y = 画面の下のふちから上へ(どちらも画面の大きさの割合。0.5 で画面のふち)
    Vector3 FootFrontRestPosition(bool kickerIsP1)
    {
        Vector2 view = kickOnBagScreen ? PlayerViewSize() : ShopViewSize();
        float side = kickerIsP1 ? -1f : 1f;
        float x = side * view.x * kickFrontCornerPosition.x;
        float y = -view.y / 2f + view.y * kickFrontCornerPosition.y + (kickOnBagScreen ? CameraFollowY : 0f);
        Vector2 nudge = FootScreenOffset(kickerIsP1);
        x += nudge.x;
        y += nudge.y;
        return new Vector3(x, y, 0f);
    }
    PlayableGraph footPreviewGraph1, footPreviewGraph2;
    (GameObject model, Sprite sprite, Vector3 rot, Vector2 offset, float size, float rotation, AnimationClip clip, float clipSpeed) footPreviewBuilt;

    void UpdateKickFootPreview()
    {
        var want = (kickFootModel, kickFootSprite, kickFootModelRotation, kickFootModelOffset, kickFootSize, kickFootRotation, kickFootClip, kickFootClipSpeed);
        bool front = kickFootFromFront;
        bool changed = !want.Equals(footPreviewBuilt) || footPreviewOnBag != (kickOnBagScreen && (kickFootExtend || front))
                       || footPreviewFront != front || footPreviewFrontRotation != kickFootFrontRotation;
        if (!kickFootPreview || changed)
        {
            if (footPreviewGraph1.IsValid()) footPreviewGraph1.Destroy();
            if (footPreviewGraph2.IsValid()) footPreviewGraph2.Destroy();
            if (footPreview1 != null) Destroy(footPreview1);
            if (footPreview2 != null) Destroy(footPreview2);
            footPreview1 = footPreview2 = null;
        }
        if (!kickFootPreview || p1 == null || p2 == null) return;
        Vector2 view = ShopViewSize();
        if (footPreview1 == null)
        {
            footPreviewBuilt = want;
            footPreviewOnBag = kickOnBagScreen && (kickFootExtend || front);
            footPreviewFront = front;
            footPreviewFrontRotation = kickFootFrontRotation;
            // 袋の画面に出すときは、1P のキックは 2P の画面に・2P のキックは 1P の画面に出す
            int layer1 = footPreviewOnBag ? p2.layer : layerShop, layer2 = footPreviewOnBag ? p1.layer : layerShop;
            // 飛ぶ向きは FlyFoot と同じ(1P は左下から右上へ・2P は右下から左上へ)
            Vector2 s1 = new Vector2(-view.x * 0.25f, -view.y / 2f - 1.5f), e1 = new Vector2(view.x / 2f + 1.5f, view.y / 2f + 1.5f);
            footPreview1 = MakeFootVisual("FootPreview_1P", p1.color, (e1 - s1).normalized, true, out footPreviewGraph1, -1f, layer1, front);
            footPreview2 = MakeFootVisual("FootPreview_2P", p2.color, (new Vector2(-e1.x, e1.y) - new Vector2(-s1.x, s1.y)).normalized, true, out footPreviewGraph2, -1f, layer2, front);
            footPreviewZ1 = front ? FootFrontZ(footPreview1) : 0f;
            footPreviewZ2 = front ? FootFrontZ(footPreview2) : 0f;
        }
        // 手前から蹴るときは、蹴り終わり(袋に届いた所)の手前の置き場所に出す
        footPreview1.transform.position = front ? FootFrontRestPosition(true) + Vector3.forward * footPreviewZ1 : FootRestPosition(true);
        footPreview2.transform.position = front ? FootFrontRestPosition(false) + Vector3.forward * footPreviewZ2 : FootRestPosition(false);
    }

    // 足の置き場所(Kick Foot Preview で出す場所。伸ばす動きは、ここから伸ばして、ここへ引っ込める)。
    // kickFootRestPosition: X = 画面の真ん中から自分の側へ(画面の幅の割合。1P は左・2P は右)・Y = 上へ(画面の高さの割合)
    // (袋の画面に出すとき(kickOnBagScreen)は、蹴られた人の画面の中で、蹴った人の側(1P のキックは左・2P は右)。持ち上げでカメラが上がったら一緒に)
    Vector3 FootRestPosition(bool isP1)
    {
        bool onBag = kickOnBagScreen && kickFootExtend;
        Vector2 view = onBag ? PlayerViewSize() : ShopViewSize();
        float side = isP1 ? -1f : 1f;
        return new Vector3(side * view.x * kickFootRestPosition.x, view.y * kickFootRestPosition.y + (onBag ? CameraFollowY : 0f), 0f);
    }

    // 自動生成の靴(つま先が右)。足の画像ができたら kickFootSprite に入れる
    static Sprite GetFootSprite()
    {
        if (footSprite != null) return footSprite;
        const int size = 64;
        var tex = new Texture2D(size, size);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool leg = x >= 10 && x <= 28 && y >= 18 && y <= 60;               // すね
                bool foot = x >= 10 && x <= 50 && y >= 4 && y <= 24;               // 足の甲と靴底
                float dx = x - 50f, dy = y - 14f;
                bool toe = dx * dx + dy * dy <= 100f;                              // 丸いつま先
                px[y * size + x] = (leg || foot || toe) ? Color.white : Color.clear;
            }
        tex.SetPixels(px);
        tex.Apply();
        footSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        return footSprite;
    }
}
