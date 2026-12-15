using UnityEngine;

// 制限時間(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs)
// ゲーム開始(エントリー画面のカウントダウンが終わったとき。エントリー画面が無ければ再生したとき)から gameTime 秒を数え、棚の画面に残り時間を出す。0 になったら「タイムアップ！」
// 出し方(Timer Gauge が ON): 棚の画面の上の空き場所に横長のゲージ。はじめは満タンで、右端から左へ減っていく。
//   ゲージの減っていく端(右端)の上にアイコン(Timer Gauge Icon。空なら Resources の TimerCart = 買い物カート)が乗って、左へ進む。
//   残りが Timer Warning Time 秒以下でゲージを赤くする。下に残りの秒数を小さく出す(Timer Gauge Show Number)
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
    SpriteRenderer timerGaugeIconSr;
    static Sprite timerCartSprite;
    static bool timerCartLoaded;

    // 横長のゲージ(右端から左へ減る)と、減っていく端に乗って進むアイコン
    void UpdateTimerGauge()
    {
        if (timerGaugeRoot == null)
        {
            timerGaugeRoot = new GameObject("TimerGauge");
            timerGaugeRoot.layer = layerShop;
            timerGaugeBack = MakeBagPart("Back", timerGaugeRoot.transform, layerShop, new Color(0f, 0f, 0f, 0.55f), 1490, false);
            timerGaugeFill = MakeBagPart("Fill", timerGaugeRoot.transform, layerShop, timerGaugeColor, 1491, false);
            timerGaugeIconSr = new GameObject("Icon").AddComponent<SpriteRenderer>();
            timerGaugeIconSr.transform.SetParent(timerGaugeRoot.transform, false);
            timerGaugeIconSr.gameObject.layer = layerShop;
            timerGaugeIconSr.sortingOrder = 1495;
        }
        timerGaugeRoot.SetActive(true);

        // 場所: 縦の棚の画面なら上の空き場所、横なら画面の上のはし
        Vector2 view = ShopViewSize();
        float spaceH = IsPortrait && portraitTopSpace > 0f ? view.y * portraitTopSpace : 2f;
        float spaceTop = view.y / 2f;
        float w = view.x * Mathf.Clamp(timerGaugeWidth, 0.1f, 1f);
        float h = Mathf.Max(0.05f, spaceH * Mathf.Clamp(timerGaugeThickness, 0.02f, 0.6f));
        float iconH = spaceH * Mathf.Clamp(timerGaugeIconSize, 0.05f, 0.9f);
        float gaugeY = spaceTop - spaceH * 0.12f - iconH * 0.85f - h / 2f;   // アイコンがゲージの上に乗る分、上をあける
        float left = -w / 2f;

        float ratio = gameTime > 0f ? Mathf.Clamp01(timeLeft / gameTime) : 0f;
        bool warn = timeLeft <= timerWarningTime;
        SetRect(timerGaugeBack, 0f, gaugeY, w + h * 0.3f, h * 1.3f);   // ふちの分だけ少し大きく
        float fw = w * ratio;
        timerGaugeFill.gameObject.SetActive(fw > 0.001f);
        SetRect(timerGaugeFill, left + fw / 2f, gaugeY, Mathf.Max(0.001f, fw), h);
        timerGaugeFill.GetComponent<SpriteRenderer>().color = warn ? timerGaugeWarningColor : timerGaugeColor;

        // アイコン: ゲージの減っていく端(右端)の上に乗せる。下のはしをゲージの上の面に合わせる
        var icon = timerGaugeIcon != null ? timerGaugeIcon : TimerCartSprite();
        timerGaugeIconSr.sprite = icon;
        timerGaugeIconSr.enabled = icon != null;
        if (icon != null)
        {
            Vector2 sz = icon.bounds.size;
            float k = iconH / Mathf.Max(0.01f, sz.y);
            timerGaugeIconSr.transform.localScale = new Vector3(k, k, 1f);
            float bob = timeLeft > 0f && !BoxEventPausingTimer && !ClashPausingTimer && !InEntry ? Mathf.Abs(Mathf.Sin(Time.time * 8f)) * iconH * 0.04f : 0f;   // 進んでいる間はコトコト揺れる
            float cx = left + fw;
            float halfW = sz.x * k / 2f;
            cx = Mathf.Clamp(cx, -view.x / 2f + halfW, view.x / 2f - halfW);   // 画面からはみ出さない
            timerGaugeIconSr.transform.position = new Vector3(cx, gaugeY + h / 2f + iconH / 2f - h * 0.2f + bob,
                                                              -0.1f) - (Vector3)(icon.bounds.center * k);
        }

        // 残りの秒数(ゲージの下に小さく)。0 になったら「タイムアップ！」
        timerText.gameObject.SetActive(timerGaugeShowNumber || timeLeft <= 0f);
        int sec = Mathf.CeilToInt(timeLeft);
        timerText.text = timeLeft > 0f ? $"{sec / 60}:{sec % 60:00}" : "タイムアップ！";
        timerText.color = warn && timeLeft > 0f ? timerGaugeWarningColor : Color.white;
        float fit = IsPortrait ? Mathf.Max(1f, view.x / 8f) : 1f;
        SetTextSize(timerText, (timeLeft > 0f ? 0.08f : 0.16f) * fit * Mathf.Max(0.5f, textScale / 2f));
        timerText.transform.position = new Vector3(0f, timeLeft > 0f ? gaugeY - h : gaugeY, 0f);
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
