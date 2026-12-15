using UnityEngine;

// 制限時間(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs)
// ゲーム開始(エントリー画面のカウントダウンが終わったとき。エントリー画面が無ければ再生したとき)から gameTime 秒を数え、棚の画面に残り時間を出す。0 になったら「タイムアップ！」
// 出し方(Timer Gauge が ON): 棚の画面の上の空き場所に横長のゲージ。はじめは満タンで、右端から左へ減っていく。
//   動画の再生バーのような細い線(残り = Timer Bar Color・過ぎた所 = Timer Bar Passed Color)。減っていく端に丸(つまみ。Timer Knob Size)があり、
//   その中にアイコン(Timer Gauge Icon。空なら Resources の TimerCart = 買い物カート)が入って、左へ進む。
//   残りが Timer Warning Time 秒以下で丸が脈打つ。数字は出さない(0 になったら「タイムアップ！」だけ)
public partial class TwoPlayerShop2D
{
    TextMesh timerText;
    float timeLeft = -1f;   // 残りの秒数(-1 = まだ数え始めていない)

    /// <summary>制限時間が 0 になったか(勝ち負けを決めるときに使う)</summary>
    public bool IsTimeUp => timeLeft == 0f;

    void UpdateGameTimer()
    {
        // 時間は表示を消していても数える
        if (timeLeft < 0f) timeLeft = Mathf.Max(0f, gameTime);
        if (!InEntry && entryPhase != -1 && !BoxEventPausingTimer && !ClashPausingTimer) timeLeft = Mathf.Max(0f, timeLeft - Time.deltaTime);   // 段ボールイベント・掴み合いの間も止める(TwoPlayerShop2D.BoxEvent.cs / .Clash.cs)   // エントリー中は数えない(TwoPlayerShop2D.Entry.cs)

        if (timerText == null)
            timerText = MakeText("GameTimer", null, layerShop, "", Color.white, 1500);
        timerText.gameObject.SetActive(showGameTimer);
        if (!showGameTimer) { if (timerGaugeRoot != null) timerGaugeRoot.SetActive(false); return; }

        if (timerGauge) { UpdateTimerGauge(); return; }
        if (timerGaugeRoot != null) timerGaugeRoot.SetActive(false);

        int sec = Mathf.CeilToInt(timeLeft);
        timerText.text = timeLeft > 0f ? $"{sec / 60}:{sec % 60:00}" : "タイムアップ！";
        timerText.color = timeLeft > timerWarningTime ? Color.white : new Color(1f, 0.35f, 0.3f);

        // 縦: 上の空き場所の真ん中 / 横: 画面の上(商品の上の段より上)
        Vector2 view = ShopViewSize();
        float y = IsPortrait && portraitTopSpace > 0f
            ? view.y / 2f - view.y * portraitTopSpace / 2f
            : view.y / 2f - 1f;
        timerText.transform.position = new Vector3(0f, y, 0f);
        float fit = IsPortrait ? Mathf.Max(1f, view.x / 8f) : 1f;   // 縦: 幅に合わせる(TIMER の目印と同じ)
        SetTextSize(timerText, 0.16f * fit * Mathf.Max(0.5f, textScale / 2f));
    }

    GameObject timerGaugeRoot;
    Transform timerGaugeBack, timerGaugeFill;
    SpriteRenderer timerKnob, timerKnobInner, timerGaugeIconSr;
    static Sprite timerCartSprite, timerCircleSprite;
    static bool timerCartLoaded;

    // 動画の再生バーのような細いゲージ(右端から左へ減る)。減っていく端に丸(つまみ)があり、その中にアイコン
    void UpdateTimerGauge()
    {
        if (timerGaugeRoot == null)
        {
            timerGaugeRoot = new GameObject("TimerGauge");
            timerGaugeRoot.layer = layerShop;
            timerGaugeBack = MakeBagPart("Passed", timerGaugeRoot.transform, layerShop, timerBarPassedColor, 1490, false);
            timerGaugeFill = MakeBagPart("Left", timerGaugeRoot.transform, layerShop, timerBarColor, 1491, false);
            timerKnob = MakeTimerPart("Knob", GetTimerCircleSprite(), 1493);
            timerKnobInner = MakeTimerPart("KnobInner", GetTimerCircleSprite(), 1494);
            timerGaugeIconSr = MakeTimerPart("Icon", null, 1495);
        }
        timerGaugeRoot.SetActive(true);

        // 場所: 縦の棚の画面なら上の空き場所の真ん中、横なら画面の上のはし
        Vector2 view = ShopViewSize();
        float spaceH = IsPortrait && portraitTopSpace > 0f ? view.y * portraitTopSpace : 2f;
        float w = view.x * Mathf.Clamp(timerGaugeWidth, 0.1f, 1f);
        float h = Mathf.Max(0.03f, spaceH * Mathf.Clamp(timerGaugeBarHeight, 0.01f, 0.6f));
        float knobD = spaceH * Mathf.Clamp(timerKnobSize, 0.05f, 0.95f);
        float gaugeY = view.y / 2f - spaceH / 2f;
        float left = -w / 2f;

        float ratio = gameTime > 0f ? Mathf.Clamp01(timeLeft / gameTime) : 0f;
        float fw = w * ratio;
        float cx = left + fw;   // 丸の真ん中 = 残りと過ぎた部分の境目
        // 過ぎた部分(右)は薄く、残り(左)は Timer Bar Color
        SetRect(timerGaugeBack, (cx + w / 2f) / 2f, gaugeY, Mathf.Max(0.001f, w / 2f - cx), h);
        timerGaugeBack.gameObject.SetActive(w / 2f - cx > 0.001f);
        timerGaugeBack.GetComponent<SpriteRenderer>().color = timerBarPassedColor;
        SetRect(timerGaugeFill, left + fw / 2f, gaugeY, Mathf.Max(0.001f, fw), h);
        timerGaugeFill.gameObject.SetActive(fw > 0.001f);
        timerGaugeFill.GetComponent<SpriteRenderer>().color = timerBarColor;

        // 丸(つまみ): 外側は Timer Bar Color、内側は白(アイコンが見えるように)。残りが少ないと脈打つ
        bool warn = timeLeft > 0f && timeLeft <= timerWarningTime;
        float pulse = warn ? 1f + 0.08f * Mathf.Sin(Time.time * 10f) : 1f;
        float kx = Mathf.Clamp(cx, -view.x / 2f + knobD / 2f, view.x / 2f - knobD / 2f);   // 画面からはみ出さない
        SetCircle(timerKnob, kx, gaugeY, knobD * pulse, timerBarColor);
        SetCircle(timerKnobInner, kx, gaugeY, knobD * 0.8f * pulse, Color.white);

        // アイコン: 丸の中に収める(縦横の長いほうが内側の丸の 0.75)
        var icon = timerGaugeIcon != null ? timerGaugeIcon : TimerCartSprite();
        timerGaugeIconSr.sprite = icon;
        timerGaugeIconSr.enabled = icon != null;
        if (icon != null)
        {
            Vector2 sz = icon.bounds.size;
            float k = knobD * 0.8f * 0.75f * pulse / Mathf.Max(0.01f, Mathf.Max(sz.x, sz.y));
            timerGaugeIconSr.transform.localScale = new Vector3(k, k, 1f);
            timerGaugeIconSr.transform.position = new Vector3(kx, gaugeY, -0.1f) - (Vector3)(icon.bounds.center * k);
        }

        // 数字は出さない。0 になったら「タイムアップ！」
        timerText.gameObject.SetActive(timeLeft <= 0f);
        int sec = Mathf.CeilToInt(timeLeft);
        timerText.text = timeLeft > 0f ? $"{sec / 60}:{sec % 60:00}" : "タイムアップ！";
        timerText.color = Color.white;
        float fit = IsPortrait ? Mathf.Max(1f, view.x / 8f) : 1f;
        SetTextSize(timerText, (timeLeft > 0f ? 0.08f : 0.16f) * fit * Mathf.Max(0.5f, textScale / 2f));
        timerText.transform.position = new Vector3(0f, timeLeft > 0f ? gaugeY - h : gaugeY, 0f);
    }

    SpriteRenderer MakeTimerPart(string objName, Sprite sprite, int order)
    {
        var sr = new GameObject(objName).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(timerGaugeRoot.transform, false);
        sr.gameObject.layer = layerShop;
        sr.sprite = sprite;
        sr.sortingOrder = order;
        return sr;
    }

    static void SetCircle(SpriteRenderer sr, float x, float y, float d, Color color)
    {
        Vector2 sz = sr.sprite.bounds.size;
        float k = d / Mathf.Max(0.01f, sz.x);
        sr.transform.localScale = new Vector3(k, k, 1f);
        sr.transform.position = new Vector3(x, y, -0.05f);
        sr.color = color;
    }

    // ふちのなめらかな白い丸(色は SpriteRenderer でかける)
    static Sprite GetTimerCircleSprite()
    {
        if (timerCircleSprite != null) return timerCircleSprite;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[n * n];
        float c = (n - 1) / 2f, r = n / 2f - 1.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f));
            }
        tex.SetPixels(px);
        tex.Apply(true);
        timerCircleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return timerCircleSprite;
    }

    // Resources の TimerCart(買い物カートの絵)。読めなければ null(アイコン無し)
    static Sprite TimerCartSprite()
    {
        if (timerCartLoaded) return timerCartSprite;
        timerCartLoaded = true;
        timerCartSprite = Resources.Load<Sprite>("TimerCart");
        if (timerCartSprite == null)
        {
            var tex = Resources.Load<Texture2D>("TimerCart");
            if (tex != null) timerCartSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
        return timerCartSprite;
    }
}
