using UnityEngine;

// 制限時間(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs)
// ゲーム開始(エントリー画面のカウントダウンが終わったとき。エントリー画面が無ければ再生したとき)から matchTime 秒を数え、棚の画面に残り時間を出す。0 になったら「タイムアップ！」
// 出し方(Timer Gauge が ON): 棚の画面の上の空き場所に横長のゲージ。はじめは満タンで、右端から左へ減っていく。
//   動画の再生バーのような細い線(残り = Timer Bar Main Color(黄色)・過ぎた所 = Timer Bar Passed Color)。減っていく端に丸(つまみ。Timer Knob Size)があり、
//   高額ラッシュ(高額商品が並び始めてから終わりまで)は、少し明るい黄色(Timer Bar Rush Color)で初めから区切り、加速の矢印(<<<)を重ねて左へ流す(Timer Rush Arrows)。
//   その中にアイコン(Timer Gauge Icon。空なら Resources の TimerCart = 買い物カート)が入って、左へ進む。
//   残りが Timer Warning Time 秒以下で丸が脈打つ。数字は出さない(0 になったら「タイムアップ！」だけ)
//   何かが起きる所(子ども kidTimes・おばあさん grannyTimes・高額商品が並び始める所・段ボールイベント)の上に「?」のマーク(Timer Event Marks。段ボールイベントだけ段ボールの絵)。
//   近づいたら(Timer Event Mark Spin Time 秒前から)コインのようにくるくる回る。始まる瞬間に回るのを止めて、少し大きくなり(Timer Event Mark Pop Scale)、少し見せてから消える(Pop Hold)。
//   何が起きるかは書かない。丸がそこに着いたら、ぽんと消える
//   タイムアップしたら、ゲージは消す(Timer Hide Gauge On Time Up)
public partial class TwoPlayerShop2D
{
    TextMesh timerText;
    float timeLeft = -1f;   // 残りの秒数(-1 = まだ数え始めていない)

    /// <summary>制限時間が 0 になったか(勝ち負けを決めるときに使う)</summary>
    public bool IsTimeUp => timeLeft == 0f;

    void UpdateGameTimer()
    {
        // 時間は表示を消していても数える
        if (timeLeft < 0f) timeLeft = Mathf.Max(0f, matchTime);
        if (!InEntry && entryPhase != -1 && !BoxEventPausingTimer && !ClashPausingTimer && !DebugNoTimeLimit) timeLeft = Mathf.Max(0f, timeLeft - Time.deltaTime);   // 段ボールイベント・掴み合いの間も止める(TwoPlayerShop2D.BoxEvent.cs / .Clash.cs)   // エントリー中は数えない(TwoPlayerShop2D.Entry.cs)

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
    Transform timerGaugeBack, timerGaugeFill, timerGaugeZone;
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
            timerGaugeBack = MakeBagPart("Passed", timerGaugeRoot.transform, layerShop, timerBarPassedColor, 1489, false);
            timerGaugeFill = MakeBagPart("Left", timerGaugeRoot.transform, layerShop, timerBarMainColor, 1490, false);
            timerGaugeZone = MakeBagPart("HighRankZone", timerGaugeRoot.transform, layerShop, timerBarRushColor, 1491, false);
            timerKnob = MakeTimerPart("Knob", GetTimerCircleSprite(), 1493);
            timerKnobInner = MakeTimerPart("KnobInner", GetTimerCircleSprite(), 1494);
            timerGaugeIconSr = MakeTimerPart("Icon", null, 1495);
        }
        // タイムアップしたら、ゲージ(線・丸・カート・「?」・矢印)は消す(「タイムアップ！」や結果の文字と重なるため。Timer Hide Gauge On Time Up)
        timerGaugeRoot.SetActive(!(IsTimeUp && timerHideGaugeOnTimeUp));

        // 場所: 縦の棚の画面なら上の空き場所の真ん中、横なら画面の上のはし
        Vector2 view = ShopViewSize();
        float spaceH = IsPortrait && portraitTopSpace > 0f ? view.y * portraitTopSpace : 2f;
        float w = view.x * Mathf.Clamp(timerGaugeWidth, 0.1f, 1f);
        float h = Mathf.Max(0.03f, spaceH * Mathf.Clamp(timerGaugeBarHeight, 0.01f, 0.6f));
        float knobD = spaceH * Mathf.Clamp(timerKnobDiameter, 0.05f, 0.95f);
        float gaugeY = view.y / 2f - spaceH / 2f;
        float left = -w / 2f;

        float ratio = matchTime > 0f ? Mathf.Clamp01(timeLeft / matchTime) : 0f;
        float fw = w * ratio;
        float cx = left + fw;   // 丸の真ん中 = 残りと過ぎた部分の境目
        // 過ぎた部分(右)は薄く、残り(左)は Timer Bar Main Color
        SetRect(timerGaugeBack, (cx + w / 2f) / 2f, gaugeY, Mathf.Max(0.001f, w / 2f - cx), h);
        timerGaugeBack.gameObject.SetActive(w / 2f - cx > 0.001f);
        timerGaugeBack.GetComponent<SpriteRenderer>().color = timerBarPassedColor;
        // 高額商品ゾーン(高額商品が並び始めてから終わりまで)は、初めから別の色で区切っておく
        float zoneAt = timerHighRankColor ? HighRankZoneStart() : -1f;   // 始まる時刻(残り秒数)。無ければ -1
        float zx = zoneAt > 0f ? left + w * Mathf.Clamp01(zoneAt / matchTime) : left;   // ゾーンの右のはし
        float zr = Mathf.Min(cx, zx);
        SetRect(timerGaugeZone, (left + zr) / 2f, gaugeY, Mathf.Max(0.001f, zr - left), h);
        timerGaugeZone.gameObject.SetActive(zr - left > 0.001f);
        timerGaugeZone.GetComponent<SpriteRenderer>().color = timerBarRushColor;
        UpdateTimerRushArrows(left, zr, zx, gaugeY, h);
        // ゾーンより前の残り
        SetRect(timerGaugeFill, (zx + cx) / 2f, gaugeY, Mathf.Max(0.001f, cx - zx), h);
        timerGaugeFill.gameObject.SetActive(cx - zx > 0.001f);
        timerGaugeFill.GetComponent<SpriteRenderer>().color = timerBarMainColor;
        // 丸がゾーンに入ったら、丸の色もゾーンの色に(ふわっと変わる)
        float hrTarget = zoneAt > 0f && !InEntry && timeLeft >= 0f && timeLeft <= zoneAt ? 1f : 0f;
        timerHighRankBlend = Mathf.MoveTowards(timerHighRankBlend, hrTarget, Time.deltaTime / 0.5f);
        Color barColor = Color.Lerp(timerBarMainColor, timerBarRushColor, timerHighRankBlend);

        // 丸(つまみ): 外側は Timer Bar Main Color、内側は白(アイコンが見えるように)。残りが少ないと脈打つ
        bool warn = timeLeft > 0f && timeLeft <= timerWarningTime;
        float pulse = warn ? 1f + 0.08f * Mathf.Sin(Time.time * 10f) : 1f;
        float kx = Mathf.Clamp(cx, -view.x / 2f + knobD / 2f, view.x / 2f - knobD / 2f);   // 画面からはみ出さない
        SetCircle(timerKnob, kx, gaugeY, knobD * pulse, barColor);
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

        UpdateTimerEventMarks(left, w, gaugeY, h, spaceH);

        // 数字は出さない。0 になったら「タイムアップ！」
        timerText.gameObject.SetActive(timeLeft <= 0f);
        int sec = Mathf.CeilToInt(timeLeft);
        timerText.text = timeLeft > 0f ? $"{sec / 60}:{sec % 60:00}" : "タイムアップ！";
        timerText.color = Color.white;
        float fit = IsPortrait ? Mathf.Max(1f, view.x / 8f) : 1f;
        SetTextSize(timerText, (timeLeft > 0f ? 0.08f : 0.16f) * fit * Mathf.Max(0.5f, textScale / 2f));
        timerText.transform.position = new Vector3(0f, timeLeft > 0f ? gaugeY - h : gaugeY, 0f);
    }

    // 高額ラッシュの所(left 〜 right。丸より左だけ)に、加速の矢印(<)を並べて左へ流す。はしでは、ふっと消える
    readonly System.Collections.Generic.List<SpriteRenderer> timerRushArrowList = new System.Collections.Generic.List<SpriteRenderer>();
    void UpdateTimerRushArrows(float left, float right, float zoneRight, float y, float barH)
    {
        float ah = barH * Mathf.Max(0.2f, timerRushArrowSize);   // 矢印の高さ
        float aw = ah * 0.6f;                                      // 矢印の幅
        float step = aw * 1.4f;                                    // 矢印の間
        float span = right - left;
        int need = timerRushArrows && timerHighRankColor && span > aw ? Mathf.CeilToInt(span / step) + 2 : 0;
        while (timerRushArrowList.Count < need)
        {
            var sr = MakeTimerPart("RushArrow", GetChevronSprite(), 1492);   // ゲージの線(1489〜1491)の上・丸(1493)より奥
            timerRushArrowList.Add(sr);
        }
        float shift = Mathf.Repeat(Time.time * Mathf.Max(0f, timerRushArrowSpeed) * step, step);   // 左へ流す
        Vector2 ss = GetChevronSprite().bounds.size;
        for (int i = 0; i < timerRushArrowList.Count; i++)
        {
            var sr = timerRushArrowList[i];
            if (i >= need) { sr.gameObject.SetActive(false); continue; }
            float x = right - aw / 2f - i * step - shift + step;   // 右はしから左へ並べる(流れる分ずらす)
            // ゾーンの外にははみ出さない。はしに近づくと、ふっと薄くなって消える
            float inL = (x - aw / 2f - left) / aw, inR = (right - (x + aw / 2f)) / aw;   // はしまでの余り(矢印の幅いくつ分)
            float a = Mathf.Clamp01(Mathf.Min(inL, inR) * 2f);
            bool on = a > 0.01f;
            sr.gameObject.SetActive(on);
            if (!on) continue;
            sr.transform.localScale = new Vector3(aw / ss.x, ah / ss.y, 1f);
            sr.transform.position = new Vector3(x, y, -0.05f);
            // 色: 矢印1つずつではなく、高額ラッシュの区間全体にかけたグラデーション(区間のどこにいるかで色が決まる。流れると色が変わる)
            float t = Mathf.Clamp01((x - left) / Mathf.Max(0.001f, zoneRight - left));   // 0 = 左はし(終わり)・1 = 右はし(ラッシュの始まり)
            Color c = timerRushArrowColorMode == TimerRushArrowColorMode.Rainbow
                ? Color.HSVToRGB(Mathf.Repeat((1f - t) * 0.83f, 1f), Mathf.Clamp01(timerRushRainbowSaturation), 1f)   // 右はし 赤 → 橙 → 黄 → 緑 → 青 → 左はし 紫
                : timerRushArrowColorMode == TimerRushArrowColorMode.Gradient
                ? Color.Lerp(timerRushArrowLeftColor, timerRushArrowRightColor, t)
                : timerRushArrowColor;   // 1色(初め。濃いオレンジ)
            sr.color = new Color(c.r, c.g, c.b, c.a * a);
        }
    }

    float timerHighRankBlend;   // 0 = いつもの色・1 = 高額商品の時間の色

    // 高額商品が並び始める時刻(残り秒数。「?」のマーク・予告と同じ条件。いちばん早く並び始めるランクの時刻)。無ければ -1
    float HighRankZoneStart()
    {
        if (matchTime <= 0f || !(rankWeighting && UseDeck && rankStartProgress != null)) return -1f;
        float first = 2f;
        for (int rank = Mathf.Clamp(highRankNoticeFrom, 1, 5); rank <= 5; rank++)
        {
            float start = rank - 1 < rankStartProgress.Length ? rankStartProgress[rank - 1] : 0f;
            if (start > 0f) first = Mathf.Min(first, start);
        }
        return first < 1f ? matchTime * (1f - first) : -1f;
    }

    // ---------- ゲージの「?」のマーク ----------
    class TimerMark { public float at; public Transform root; public float popTime = -1f; public float spinAngle; public float spinX = 1f; }
    readonly System.Collections.Generic.Dictionary<string, TimerMark> timerMarks = new System.Collections.Generic.Dictionary<string, TimerMark>();
    readonly System.Collections.Generic.List<(string key, float at)> timerEvents = new System.Collections.Generic.List<(string, float)>();
    readonly System.Collections.Generic.List<string> timerMarkRemove = new System.Collections.Generic.List<string>();

    // 何かが起きる時刻(残り秒数)の一覧
    void CollectTimerEvents()
    {
        timerEvents.Clear();
        if (matchTime <= 0f) return;
        if (kidEnabled && kidTimes != null)
            for (int i = 0; i < kidTimes.Length; i++) timerEvents.Add(($"kid{i}", kidTimes[i]));
        if (grannyEnabled && grannyTimes != null)
            for (int i = 0; i < grannyTimes.Length; i++) timerEvents.Add(($"granny{i}", grannyTimes[i]));
        // 高額商品が並び始める所(予告と同じランク。TwoPlayerShop2D.Notice.cs)
        if (rankWeighting && UseDeck && rankStartProgress != null)
            for (int rank = Mathf.Clamp(highRankNoticeFrom, 1, 5); rank <= 5; rank++)
            {
                float start = rank - 1 < rankStartProgress.Length ? rankStartProgress[rank - 1] : 0f;
                if (start > 0f) timerEvents.Add(($"rank{rank}", matchTime * (1f - start)));
            }
        if (boxEventEnabled) timerEvents.Add(("box", matchTime - Mathf.Max(0f, boxEventTime)));
    }

    void UpdateTimerEventMarks(float left, float w, float gaugeY, float h, float spaceH)
    {
        if (timerEventMarks && !shooterOn) CollectTimerEvents(); else timerEvents.Clear();
        float d = spaceH * Mathf.Clamp(timerEventMarkSize, 0.05f, 0.6f);
        float y = gaugeY + h / 2f + d * Mathf.Max(0f, timerEventMarkGap);   // ゲージのすぐ上(しっぽの先が線の近くに来る)
        var seen = new System.Collections.Generic.HashSet<string>();
        foreach (var (key, at) in timerEvents)
        {
            if (at <= 0f || at >= matchTime) continue;
            seen.Add(key);
            if (!timerMarks.TryGetValue(key, out var m))
            {
                if (timeLeft >= 0f && timeLeft <= at) continue;   // もう過ぎている(途中で ON にしたとき)
                m = timerMarks[key] = new TimerMark { at = at, root = BuildTimerMark(key) };
            }
            m.at = at;
            // もう一度試合が始まった(残り時間が戻った)ら、消えたマークを作り直す
            if (m.popTime >= 0f && timeLeft > at + 0.5f)
            {
                if (m.root != null) Destroy(m.root.gameObject);
                timerMarks.Remove(key);
                continue;
            }
            float x = left + w * Mathf.Clamp01(at / matchTime);
            // 丸が着いたら、ぽんと大きくなって消える
            if (m.popTime < 0f && timeLeft >= 0f && timeLeft <= at && !InEntry) m.popTime = 0f;
            float s = 1f;
            if (m.popTime >= 0f)
            {
                // 始まる瞬間: 回るのを止めて正面を向き、少し大きくなって(0.15秒で 1.4 倍 → 0.15秒で 1.25 倍)、
                // そのまま Timer Event Mark Pop Hold 秒見せてから、ふっと消える(0.3秒)
                m.popTime += Time.deltaTime;
                float t = m.popTime, hold = Mathf.Max(0f, timerEventMarkPopHold);
                float big = Mathf.Max(1f, timerEventMarkPopScale);
                s = t < 0.15f ? Mathf.Lerp(1f, big * 1.12f, t / 0.15f)
                  : t < 0.3f ? Mathf.Lerp(big * 1.12f, big, (t - 0.15f) / 0.15f)
                  : big;
                m.spinX = Mathf.Lerp(m.spinX, 1f, Mathf.Clamp01(Time.deltaTime * 25f));   // 回っていた幅から、すっと正面に戻す
                float fade = Mathf.Clamp01((t - 0.3f - hold) / 0.3f);
                foreach (var sr in m.root.GetComponentsInChildren<SpriteRenderer>()) { var c = sr.color; c.a = 1f - fade; sr.color = c; }
                foreach (var tm in m.root.GetComponentsInChildren<TextMesh>()) { var c = tm.color; c.a = 1f - fade; tm.color = c; }
                if (fade >= 1f) { m.root.gameObject.SetActive(false); continue; }
            }
            else
            {
                // 近づいてきたら(Timer Event Mark Spin Time 秒前から)、コインのようにくるくる回って知らせる
                // (たての軸で回る = 横の幅が 1 → 0 → 1 と変わる。着くまでに近いほど速く回る)
                float near = timeLeft - at;
                float spinFrom = Mathf.Max(0f, timerEventMarkSpinTime);
                m.root.localRotation = Quaternion.identity;
                m.spinX = 1f;
                if (near > 0f && near < spinFrom)
                {
                    float speed = Mathf.Max(0f, timerEventMarkSpinSpeed) * Mathf.Lerp(1.8f, 1f, near / Mathf.Max(0.01f, spinFrom));   // 1秒に何回転
                    m.spinAngle += speed * 360f * Time.deltaTime;
                    m.spinX = Mathf.Max(0.06f, Mathf.Abs(Mathf.Cos(m.spinAngle * Mathf.Deg2Rad)));   // 裏返った「?」が鏡写しにならないように、幅だけ変える
                }
                else m.spinAngle = 0f;
                foreach (var sr in m.root.GetComponentsInChildren<SpriteRenderer>())
                    sr.color = sr.name == "Pin" || sr.name == "Tail" ? timerEventMarkColor : sr.color;
            }
            m.root.position = new Vector3(x, y, -0.05f);
            m.root.localScale = new Vector3(d * s * m.spinX, d * s, 1f);
        }
        // 一覧から消えた(OFF にした・時刻を変えた)マークは消す
        timerMarkRemove.Clear();
        foreach (var kv in timerMarks) if (!seen.Contains(kv.Key)) timerMarkRemove.Add(kv.Key);
        foreach (var key in timerMarkRemove)
        {
            if (timerMarks[key].root != null) Destroy(timerMarks[key].root.gameObject);
            timerMarks.Remove(key);
        }
    }

    // 「?」のマーク1つ(大きさ 1 の丸と、下向きのしっぽ。丸の真ん中に黒い「?」)。大きさは root の localScale で決める
    Transform BuildTimerMark(string key)
    {
        var root = new GameObject($"TimerMark_{key}").transform;
        root.SetParent(timerGaugeRoot.transform, false);
        root.gameObject.layer = layerShop;
        var tail = MakeBagPart("Tail", root, layerShop, timerEventMarkColor, 1496, false);
        tail.localPosition = new Vector3(0f, -0.42f, 0f);
        tail.localRotation = Quaternion.Euler(0f, 0f, 45f);
        tail.localScale = new Vector3(0.38f, 0.38f, 1f);
        var pin = new GameObject("Pin").AddComponent<SpriteRenderer>();
        pin.transform.SetParent(root, false);
        pin.gameObject.layer = layerShop;
        pin.sprite = GetTimerCircleSprite();
        pin.sortingOrder = 1497;
        pin.color = timerEventMarkColor;
        float k = 1f / Mathf.Max(0.01f, pin.sprite.bounds.size.x);
        pin.transform.localScale = new Vector3(k, k, 1f);
        // 段ボールイベント(キックのチュートリアル)は「?」の代わりに段ボールの絵(TwoPlayerShop2D.BoxEvent.cs の GetBoxSprite)
        if (key == "box")
        {
            var box = new GameObject("Box").AddComponent<SpriteRenderer>();
            box.transform.SetParent(root, false);
            box.gameObject.layer = layerShop;
            box.sprite = GetBoxSprite();
            box.sortingOrder = 1498;
            Vector2 bs = box.sprite.bounds.size;
            float bk = 0.66f / Mathf.Max(0.01f, Mathf.Max(bs.x, bs.y));   // 丸(直径 1)の中に収める
            box.transform.localScale = new Vector3(bk, bk, 1f);
            box.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            return root;
        }
        var q = MakeText("Q", root, layerShop, "?", new Color(0.1f, 0.1f, 0.1f), 1498);
        q.fontStyle = FontStyle.Bold;
        q.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        SetTextSize(q, 0.11f);   // 大きさ 1 の丸に収まる文字(root の大きさで一緒に変わる)
        return root;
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
