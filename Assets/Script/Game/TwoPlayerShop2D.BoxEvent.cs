using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// キックのチュートリアル「段ボールイベント」(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「キックのチュートリアル(段ボールイベント)」)
// 試合が始まって boxEventTime 秒(20秒)たったら、棚の画面を段ボールでふさいで、商品を取れなくする。
//  - 棚の左半分は 1P の段ボール、右半分は 2P の段ボール。2人ともキック(X → X)すると、段ボールが吹き飛ぶ(下の流れ)
//  - 段ボールが吹き飛んだら「棚が開いた！」→ 棚がまた使えるようになる。それまでは2人とも商品を取れない(TryPickUp)
//  - 始まるときに、2人ともキックのゲージを 0 から boxEventFillStep 秒ごとに1つずつ満タンまでためる(boxEventGiveCharge。キックを知らなくても蹴れるように)
//  - この間、1P/2P の画面を暗くして、キックの表示(足のマーク・満タンならランプ)のまわりだけ丸く明るくする(boxEventSpotlight)。
//    満タンになったら画面の真ん中に「Xボタンを押して蹴れ！」(boxEventKickText)。X でゲージ(威力)を出したら暗さを消す
//  - このイベントの前は、キックの表示を出さず、キックもできない(boxEventHideKickUntil)
//  - 片方が蹴っただけでは、段ボールは壊れず、袋も画面も揺れない(足は飛ぶ。KickImpact で揺らさず BoxEventFootLanded)。
//    2人とも蹴って足が届いたら、真ん中の棚の画面を暗くして、2人の袋を boxEventAfterDarkTime 秒(3秒)揺らす。
//    揺れが収まったら、棚の画面を明るく戻して、段ボールを吹き飛ばす → 「棚が開いた！」→ いつもどおり
//  - 棚の画面は、段ボールが出てキックのゲージがたまる所から、袋の揺れが収まって段ボールが消えるまで、ずっと暗くしておく(boxEventDarkShop。boxShopBright で明るく戻す)
//    暗い間は「キックすると相手の袋の商品が揺れる！」(boxEventShakeText)を出し、2人の袋と袋の画面を揺らし続ける
//    (boxEventAfterShake・boxEventAfterScreenShake。BoxAfterShakeBag / BoxAfterShakeScreen)。袋の商品が揺れることに気付いてもらうため。
//    この間もイベント中のままなので、棚は動かず、操作もできない(2人とも蹴ったあとなので、キックもできない)
//  - この間は制限時間を止める(boxEventPauseTimer。TwoPlayerShop2D.Timer.cs)
//  - この間は、キック(X)以外の操作(カーソル・掴む/離す・回す)はできない(TwoPlayerShop2D.cs の Update)
//  - 始まるときに商品を掴んでいたら、その商品はいったん消して(棚の操作に戻して)、キックできるようにする。終わったら、また掴んだ状態に戻す(boxStash)
//  - 段ボールの絵はスクリプトで描く(GetBoxSprite)。シーンは使わない
public partial class TwoPlayerShop2D
{
    bool boxEventActive, boxEventDone;
    readonly bool[] boxEventKicked = new bool[2];
    readonly List<SpriteRenderer>[] boxEventBoxes = { new List<SpriteRenderer>(), new List<SpriteRenderer>() };
    GameObject boxEventRoot;
    TextMesh boxEventBanner, boxEventStatus;
    readonly TextMesh[] boxEventPlayerText = new TextMesh[2];
    static Sprite boxSprite;
    bool boxEventAfter;          // 2人とも蹴ったあと(棚の画面を暗くしている)
    bool boxShakeOn;             // 2人の袋と袋の画面を揺らしている
    bool boxShopBright;          // 棚の画面を明るく戻した(段ボールが消えるとき)
    bool boxAfterStarted;        // 2人とも蹴ったあとの流れ(FinishBoxEvent)を始めた
    float boxBothKickedAt;       // 2人目が蹴った時刻
    readonly bool[] boxEventLanded = new bool[2];   // 足が袋に届いた
    float boxAfterDarkNow;       // 今の暗さ(0〜1。ふわっと変える)
    Transform boxAfterDark;      // 棚の画面の暗い幕
    readonly GameObject[] boxStash = new GameObject[2];   // 始まるときに掴んでいた商品(いったん消しておく)

    bool BoxEventPausingTimer => boxEventActive && boxEventPauseTimer;

    // チュートリアルの前は、キックの表示を出さず、蹴れない(boxEventHideKickUntil)
    bool KickHiddenBeforeTutorial => boxEventEnabled && boxEventHideKickUntil && !boxEventActive && !boxEventDone;

    // チュートリアルで、まわりを暗くしてキックの表示だけ明るくしている(まだ蹴っていない・キックのゲージ(威力)を出していない人)
    bool BoxSpotlightOn(Player p)
    {
        if (!boxEventActive || !boxEventSpotlight || p == null) return false;
        int i = p == p1 ? 0 : 1;
        return !boxEventKicked[i] && p.kick == null;
    }

    readonly float[] boxFillTimer = new float[2];
    readonly Transform[][] boxSpot = new Transform[2][];   // [プレイヤー][穴・左・右・上・下] 暗い幕
    static Sprite spotHoleSprite;

    // LateUpdate から毎フレーム
    void UpdateBoxEvent()
    {
        if (!boxEventEnabled || p1 == null || p2 == null) return;
        if (!boxEventActive)
        {
            if (boxEventDone || InEntry || entryPhase == -1 || shooterOn || IsTimeUp || timeLeft < 0f || matchTime <= 0f) return;
            if (matchTime - timeLeft >= Mathf.Max(0f, boxEventTime)) StartBoxEvent();
            return;
        }
        if (IsTimeUp) { EndBoxEvent(); return; }

        // 1P/2P の画面: キックのゲージを 0 から1つずつためる → 満タンで「Xボタンを押して蹴れ！」。まわりは暗く、キックの表示だけ明るく
        Vector2 pv = PlayerViewSize();
        int need = Mathf.Max(1, kickChargeItems);
        for (int i = 0; i < 2; i++)
        {
            var p = i == 0 ? p1 : p2;
            if (boxEventGiveCharge && !boxEventKicked[i] && p.kickChargeCount < need)
            {
                boxFillTimer[i] += Time.deltaTime;
                if (boxFillTimer[i] >= Mathf.Max(0.05f, boxEventFillStep)) { boxFillTimer[i] = 0f; p.kickChargeCount++; }
            }
            bool full = p.kickChargeCount >= need;
            var tm = boxEventPlayerText[i];
            if (tm != null)
            {
                tm.text = boxAfterStarted ? boxEventShakeText
                        : boxEventKicked[i] ? "OK！\n相手を待っている…"
                        : p.held != null ? "商品を落としてから\nXでキック！"
                        : p.kick != null ? ""
                        : full ? boxEventKickText : "キックのゲージが たまっていく…";
                tm.color = boxEventKicked[i] ? new Color(0.5f, 1f, 0.5f) : full ? new Color(1f, 0.85f, 0.2f) : Color.white;
                tm.GetComponent<MeshRenderer>().sortingOrder = 3450;   // 暗い幕より手前
                SetTextSize(tm, FitSize(tm.text, pv.x * 0.85f, pv.y * 0.16f, 0.12f));
                tm.transform.position = new Vector3(0f, CameraYOf(p), -1f);   // 画面の真ん中
                float pulse = full && !boxEventKicked[i] ? 1f + 0.06f * Mathf.Sin(Time.time * 6f) : 1f;
                tm.transform.localScale = Vector3.one * pulse;
            }
            UpdateBoxSpotlight(i, p, full, pv);
        }
        // 念のため: 2人とも蹴ったのに足が届かないまま(BoxEventFootLanded が来ない)なら、少し待って始める
        if (!boxAfterStarted && boxEventKicked[0] && boxEventKicked[1] && Time.time - boxBothKickedAt > 3f) StartBoxAfter();
        UpdateBoxAfterDark();
        if (boxEventStatus != null)
            boxEventStatus.text = $"{p1.name} {(boxEventKicked[0] ? "OK！" : "まだ")}　　{p2.name} {(boxEventKicked[1] ? "OK！" : "まだ")}";
    }

    void StartBoxEvent()
    {
        boxEventActive = true;
        boxEventKicked[0] = boxEventKicked[1] = false;
        boxEventLanded[0] = boxEventLanded[1] = false;
        boxAfterStarted = boxShakeOn = boxShopBright = false;
        // 掴んでいる商品は、いったん消して棚の操作に戻す(キックは商品を持っていると出せないため)。終わったら戻す(EndBoxEvent)
        for (int i = 0; i < 2; i++)
        {
            var p = i == 0 ? p1 : p2;
            boxStash[i] = p.held;
            if (p.held == null) continue;
            p.held.SetActive(false);
            p.held = null;
            p.inShop = true;
        }
        lastEvent = "段ボールで棚がふさがれた！ 2人ともキックで壊そう";
        Debug.Log($"[Shop2D] {lastEvent}");
        boxEventRoot = new GameObject("BoxEvent");
        boxEventRoot.layer = layerShop;

        // 段ボール: 棚の範囲を、左半分(1P)・右半分(2P)に分けて、それぞれ 2列 x 段の数 だけ積む(少し傾けて、少し重ねる)
        Rect a = ShelfArea();
        int rows = Mathf.Max(1, ShelfRows);
        float cw = a.width / 4f, ch = a.height / rows;
        var rnd = new System.Random(7);
        for (int side = 0; side < 2; side++)
        {
            boxEventBoxes[side].Clear();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < 2; c++)
                {
                    var sr = new GameObject("Box").AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(boxEventRoot.transform, false);
                    sr.gameObject.layer = layerShop;
                    sr.sprite = GetBoxSprite();
                    sr.sortingOrder = 2600 + r * 4 + c;
                    float x = a.xMin + cw * (side * 2 + c + 0.5f);
                    float y = a.yMax - ch * (r + 0.5f);
                    Vector2 ss = sr.sprite.bounds.size;
                    float k = 1.12f;   // 少し大きくして、すき間なくふさぐ
                    sr.transform.localScale = new Vector3(cw * k / ss.x, ch * k / ss.y, 1f);
                    sr.transform.position = new Vector3(x + (float)(rnd.NextDouble() - 0.5) * cw * 0.08f, y + (float)(rnd.NextDouble() - 0.5) * ch * 0.06f, -0.5f);
                    sr.transform.rotation = Quaternion.Euler(0f, 0f, (float)(rnd.NextDouble() - 0.5) * 8f);
                    boxEventBoxes[side].Add(sr);
                }
        }

        // 棚の画面の文字
        Vector2 sv = ShopViewSize();
        boxEventBanner = MakeText("BoxBanner", boxEventRoot.transform, layerShop, "段ボールで棚がふさがれた！\n2人ともキック(X)で壊せ！", new Color(1f, 0.9f, 0.3f), 2690);
        boxEventBanner.fontStyle = FontStyle.Bold;
        SetTextSize(boxEventBanner, FitSize(boxEventBanner.text, sv.x * 0.9f, sv.y * 0.14f, 0.12f));
        boxEventBanner.transform.position = new Vector3(0f, a.yMax - a.height * 0.12f, -1f);
        boxEventStatus = MakeText("BoxStatus", boxEventRoot.transform, layerShop, "", Color.white, 2690);
        boxEventStatus.fontStyle = FontStyle.Bold;
        SetTextSize(boxEventStatus, FitSize("1P OK！　　2P OK！", sv.x * 0.8f, sv.y * 0.06f, 0.08f));
        boxEventStatus.transform.position = new Vector3(0f, a.yMin + a.height * 0.08f, -1f);

        // 1P/2P の画面の文字
        for (int i = 0; i < 2; i++)
        {
            var p = i == 0 ? p1 : p2;
            boxEventPlayerText[i] = MakeText($"BoxPlayerText{i + 1}", boxEventRoot.transform, p.layer, "", Color.white, 2690);
            boxEventPlayerText[i].fontStyle = FontStyle.Bold;
        }

        // キックを知らなくても蹴れるように、2人ともゲージを 0 からゆっくり満タンまでためる(UpdateBoxEvent。たまっていくのを見せる)
        if (boxEventGiveCharge)
            foreach (var p in new[] { p1, p2 }) { p.kickChargeCount = 0; p.kickCooldown = 0f; }
        boxFillTimer[0] = boxFillTimer[1] = 0f;
    }

    // イベント中のキック(LockKick から)。イベント中なら true。
    // 片方が蹴っただけでは、袋も画面も揺らさない(足は飛ぶ)。2人とも蹴って、足が届いたら、まとめて揺らす(BoxEventFootLanded → FinishBoxEvent)
    bool BoxEventKick(Player p)
    {
        if (!boxEventActive) return false;
        int i = p == p1 ? 0 : 1;
        if (!boxEventKicked[i])
        {
            boxEventKicked[i] = true;
            lastEvent = $"{p.name}がキックした！";
            Debug.Log($"[Shop2D] {lastEvent}");
            if (boxEventKicked[0] && boxEventKicked[1]) boxBothKickedAt = Time.time;
        }
        return true;
    }

    // イベント中のキックの足が、相手の袋に届いた(KickImpact から。このときは揺らさない)。2人とも届いたら、揺らし始める
    void BoxEventFootLanded(Player from)
    {
        if (!boxEventActive) return;
        boxEventLanded[from == p1 ? 0 : 1] = true;
        if (boxEventKicked[0] && boxEventKicked[1] && boxEventLanded[0] && boxEventLanded[1]) StartBoxAfter();
    }

    void StartBoxAfter()
    {
        if (boxAfterStarted) return;
        boxAfterStarted = true;
        StartCoroutine(FinishBoxEvent());
    }

    // その側の段ボールを吹き飛ばす(回りながら外へ飛んで、小さくなって消える)
    IEnumerator BreakBoxes(int side)
    {
        var boxes = new List<SpriteRenderer>(boxEventBoxes[side]);
        if (boxes.Count > 0)
        {
            Vector3 c = Vector3.zero;
            foreach (var b in boxes) c += b.transform.position;
            c /= boxes.Count;
            StartCoroutine(Popup(layerShop, (Vector2)c, "バキッ！！", new Color(1f, 0.5f, 0.2f), 0.16f));
        }
        var vel = new List<Vector3>();
        var spin = new List<float>();
        var start = new List<Vector3>();
        foreach (var b in boxes)
        {
            float dir = side == 0 ? -1f : 1f;
            vel.Add(new Vector3(dir * Random.Range(4f, 9f), Random.Range(4f, 10f), 0f));
            spin.Add(Random.Range(-540f, 540f));
            start.Add(b.transform.localScale);
        }
        const float time = 0.8f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            for (int k = 0; k < boxes.Count; k++)
            {
                var b = boxes[k];
                if (b == null) continue;
                vel[k] += Vector3.down * 18f * Time.deltaTime;
                b.transform.position += vel[k] * Time.deltaTime;
                b.transform.Rotate(0f, 0f, spin[k] * Time.deltaTime);
                b.transform.localScale = start[k] * Mathf.Lerp(1f, 0.6f, t / time);
                b.color = new Color(1f, 1f, 1f, 1f - t / time);
            }
            yield return null;
        }
        foreach (var b in boxes) if (b != null) Destroy(b.gameObject);
        boxEventBoxes[side].Clear();
    }

    IEnumerator FinishBoxEvent()
    {
        if (boxEventAfterDarkTime <= 0f)
        {
            boxShopBright = true;
            if (boxEventBanner != null)
            {
                boxEventBanner.text = "棚が開いた！";
                boxEventBanner.color = new Color(0.5f, 1f, 0.5f);
            }
            StartCoroutine(BreakBoxes(0));
            StartCoroutine(BreakBoxes(1));
            yield return new WaitForSeconds(1.2f);
            EndBoxEvent();
            yield break;
        }
        // 2人とも蹴った: 棚の画面を暗くして、真ん中に「キックすると相手の袋の商品が揺れる！」。袋の画面に目を向けてもらう
        boxEventAfter = true;
        boxShakeOn = true;
        if (boxEventBanner != null)
        {
            Vector2 sv = ShopViewSize();
            boxEventBanner.text = boxEventShakeText;
            boxEventBanner.color = new Color(1f, 0.9f, 0.3f);
            SetTextSize(boxEventBanner, FitSize(boxEventBanner.text, sv.x * 0.9f, sv.y * 0.22f, 0.14f));
            boxEventBanner.transform.position = new Vector3(0f, 0f, -1f);   // 棚の画面の真ん中
        }
        if (boxEventStatus != null) boxEventStatus.gameObject.SetActive(false);
        // 暗い間は、2人の袋と袋の画面をずっと揺らし続ける(終わりにふわっと止まる)
        foreach (var p in new[] { p1, p2 })
        {
            float dir = p == p1 ? -1f : 1f;
            if (kickShakeBag && boxEventAfterShake > 0f && p.bag != null && p.bag.body != null)
            {
                if (p.shakeRoutine != null) StopCoroutine(p.shakeRoutine);
                p.shakeRoutine = StartCoroutine(BoxAfterShakeBag(p, dir));
            }
            if (kickShakeScreen && boxEventAfterScreenShake > 0f && kickScreenShake > 0f)
            {
                if (p.screenShakeRoutine != null) StopCoroutine(p.screenShakeRoutine);
                p.screenShakeRoutine = StartCoroutine(BoxAfterShakeScreen(p, dir));
            }
        }
        yield return new WaitForSeconds(Mathf.Max(0.3f, boxEventAfterDarkTime));
        boxShakeOn = false;                       // 揺れを止める(ふわっと小さくなる)
        yield return new WaitForSeconds(0.5f);    // 揺れが収まるのを待つ
        // 揺れが収まったら、棚の画面を明るく戻して、段ボールを吹き飛ばす
        boxEventAfter = false;
        boxShopBright = true;
        if (boxEventBanner != null)
        {
            boxEventBanner.text = "棚が開いた！";
            boxEventBanner.color = new Color(0.5f, 1f, 0.5f);
        }
        StartCoroutine(BreakBoxes(0));
        StartCoroutine(BreakBoxes(1));
        yield return new WaitForSeconds(1.2f);
        EndBoxEvent();
    }

    // 棚の画面が暗い間(boxEventAfter)、袋を左右にずっと揺らす。中の商品は袋に押されて動く。終わったらふわっと止めて元の位置へ
    IEnumerator BoxAfterShakeBag(Player p, float dir)
    {
        var body = p.bag.body;
        float amp = kickShakeMax * Mathf.Max(0f, boxEventAfterShake);
        float up = kickShakeUp * Mathf.Max(0f, boxEventAfterShake);
        float env = 0f;
        for (float time = 0f; ; time += Time.fixedDeltaTime)
        {
            env = Mathf.MoveTowards(env, boxShakeOn ? 1f : 0f, Time.fixedDeltaTime / 0.3f);
            if (!boxShakeOn && env <= 0f) break;
            foreach (var go in p.inBag)   // 袋の中で止まっている商品を起こす
            {
                var rb = go != null ? go.GetComponent<Rigidbody2D>() : null;
                if (rb != null) rb.WakeUp();
            }
            float wave = time * kickShakeFrequency * Mathf.PI * 2f;
            body.MovePosition(new Vector2(dir * amp * env * Mathf.Sin(wave), up * env * Mathf.Abs(Mathf.Sin(wave))));
            yield return new WaitForFixedUpdate();
        }
        body.MovePosition(Vector2.zero);
        p.shakeRoutine = null;
    }

    // 棚の画面が暗い間(boxEventAfter)、袋の画面(カメラ)を左右にずっと揺らす。終わったらふわっと止めて元の位置へ
    IEnumerator BoxAfterShakeScreen(Player p, float dir)
    {
        if (switcher == null || p.screen < 0 || p.screen >= switcher.screens.Length) { p.screenShakeRoutine = null; yield break; }
        var cam = switcher.screens[p.screen].camera;
        if (cam == null) { p.screenShakeRoutine = null; yield break; }
        if (!p.hasCameraBase) { p.cameraBase = cam.transform.position; p.hasCameraBase = true; }
        float amp = kickScreenShake * Mathf.Max(0f, boxEventAfterScreenShake);
        float speed = Mathf.PI * 7f / Mathf.Max(0.05f, kickScreenShakeTime);   // キックで揺れるときと同じ速さ
        float env = 0f;
        for (float time = 0f; ; time += Time.deltaTime)
        {
            env = Mathf.MoveTowards(env, boxShakeOn ? 1f : 0f, Time.deltaTime / 0.3f);
            if (!boxShakeOn && env <= 0f) break;
            float shift = dir * amp * env * Mathf.Sin(time * speed);
            cam.transform.position = new Vector3(p.cameraBase.x - shift, CameraYOf(p), p.cameraBase.z);
            yield return null;
        }
        cam.transform.position = new Vector3(p.cameraBase.x, CameraYOf(p), p.cameraBase.z);
        p.screenShakeRoutine = null;
    }

    // 2人ともどけた直後の、棚の画面の暗い幕(段ボール(2600〜)より手前・文字(2690)より奥)
    void UpdateBoxAfterDark()
    {
        // 段ボールイベントの間ずっと(boxEventDarkShop)、または2人とも蹴ったあと(boxEventAfter)は暗くする。段ボールが消えるときに明るく(boxShopBright)
        bool dark = boxEventAfter || (boxEventDarkShop && boxEventActive && !boxShopBright);
        boxAfterDarkNow = Mathf.MoveTowards(boxAfterDarkNow, dark ? 1f : 0f, Time.deltaTime / 0.3f);
        if (boxAfterDark == null)
        {
            if (boxAfterDarkNow <= 0f || boxEventRoot == null) return;
            boxAfterDark = MakeBagPart("AfterDark", boxEventRoot.transform, layerShop, Color.black, 2680, false);
        }
        boxAfterDark.gameObject.SetActive(boxAfterDarkNow > 0f);
        if (boxAfterDarkNow <= 0f) return;
        Vector2 sv = ShopViewSize();
        SetRect(boxAfterDark, 0f, 0f, sv.x * 2f, sv.y * 2f);   // 画面より広めに
        boxAfterDark.position = new Vector3(0f, 0f, -0.9f);
        boxAfterDark.GetComponent<SpriteRenderer>().color = new Color(0f, 0f, 0f, Mathf.Clamp01(boxEventAfterDarkAmount) * boxAfterDarkNow);
    }

    // 暗い幕: 画面全体を暗くして、キックの表示(足のマーク。満タンならランプ)のまわりだけ丸く明るく残す。
    // 丸い穴の絵1枚 + そのまわりを埋める四角4枚(上下左右)
    void UpdateBoxSpotlight(int i, Player p, bool full, Vector2 pv)
    {
        bool on = BoxSpotlightOn(p);
        if (boxSpot[i] == null)
        {
            if (!on) return;
            boxSpot[i] = new Transform[5];
            for (int k = 0; k < 5; k++) boxSpot[i][k] = MakeBagPart($"Spot{k}", boxEventRoot.transform, p.layer, Color.black, 3400, false);
            boxSpot[i][0].GetComponent<SpriteRenderer>().sprite = GetSpotHoleSprite();
        }
        foreach (var t in boxSpot[i]) t.gameObject.SetActive(on);
        if (!on) return;
        Color dark = new Color(0f, 0f, 0f, Mathf.Clamp01(boxEventSpotlightDark));
        foreach (var t in boxSpot[i]) t.GetComponent<SpriteRenderer>().color = dark;
        // 明るくする所: 満タンならランプ、まだなら足のマーク
        Vector3 c = full && p.kickLampRoot != null && p.kickLampRoot.gameObject.activeSelf ? p.kickLampRoot.position : p.kickIconCenter;
        float R = full ? Mathf.Max(0.3f, kickLampSize) * 0.8f : Mathf.Max(0.3f, kickIconSize) * 0.95f;
        if (UseKickUi) R = Mathf.Max(0.3f, kickUiSize) * (full ? 0.85f : 0.65f);   // 画像のキックのマーク(満タンなら下の「Xでキック」まで)
        float q = R * 2f / 0.85f;   // 穴の絵の大きさ(絵の中の丸は 0.85)
        float cy = CameraYOf(p);
        float L = -pv.x, Rr = pv.x, T = cy + pv.y, Bm = cy - pv.y;   // 画面より広めに
        SetRect(boxSpot[i][0], c.x, c.y, q, q);
        SetRect(boxSpot[i][1], (L + c.x - q / 2f) / 2f, cy, (c.x - q / 2f) - L, T - Bm);
        SetRect(boxSpot[i][2], (c.x + q / 2f + Rr) / 2f, cy, Rr - (c.x + q / 2f), T - Bm);
        SetRect(boxSpot[i][3], c.x, (c.y + q / 2f + T) / 2f, q, T - (c.y + q / 2f));
        SetRect(boxSpot[i][4], c.x, (Bm + c.y - q / 2f) / 2f, q, (c.y - q / 2f) - Bm);
        foreach (var t in boxSpot[i]) t.position = new Vector3(t.position.x, t.position.y, -0.8f);
    }

    // 丸い穴の絵(まわりは白、真ん中の丸は透明。ふちはぼかす)。色(黒・半透明)をかけて使う
    static Sprite GetSpotHoleSprite()
    {
        if (spotHoleSprite != null) return spotHoleSprite;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        float r = n / 2f * 0.85f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - n / 2f + 0.5f) * (x - n / 2f + 0.5f) + (y - n / 2f + 0.5f) * (y - n / 2f + 0.5f));
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((d - r) / 6f + 0.5f));
            }
        tex.SetPixels(px);
        tex.Apply();
        spotHoleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return spotHoleSprite;
    }

    void EndBoxEvent()
    {
        boxEventActive = false;
        boxEventDone = true;
        if (boxEventRoot != null) Destroy(boxEventRoot);
        boxEventRoot = null;
        boxSpot[0] = boxSpot[1] = null;
        boxEventAfter = false;
        boxShakeOn = false;
        boxAfterDarkNow = 0f;
        boxAfterDark = null;   // boxEventRoot と一緒に消える
        // いったん消していた商品を、また掴んだ状態に戻す
        for (int i = 0; i < 2; i++)
        {
            var p = i == 0 ? p1 : p2;
            var go = boxStash[i];
            boxStash[i] = null;
            if (go == null || p == null) continue;
            if (p.kick != null) EndKickGauge(p);
            go.SetActive(true);
            p.held = go;
            p.inShop = false;
            go.transform.position = new Vector3(p.ownPos.x, p.ownPos.y, 0f);
        }
        lastEvent = "棚が開いた！ 商品を取れるようになった";
    }

    // 段ボールの絵: 茶色の箱・ふちは濃く・真ん中に横のガムテープ・上のふたの合わせ目
    static Sprite GetBoxSprite()
    {
        if (boxSprite != null) return boxSprite;
        const int w = 96, h = 72;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[w * h];
        Color body = new Color(0.78f, 0.58f, 0.36f), edge = new Color(0.5f, 0.35f, 0.2f), tape = new Color(0.86f, 0.75f, 0.55f), seam = new Color(0.62f, 0.45f, 0.27f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = body;
                if (Mathf.Abs(y - h * 0.62f) < h * 0.08f) c = tape;                        // ガムテープ
                else if (Mathf.Abs(x - w / 2f) < 1.2f && y > h * 0.62f) c = seam;           // ふたの合わせ目
                if (x < 3 || x >= w - 3 || y < 3 || y >= h - 3) c = edge;                    // ふち
                c *= 0.92f + 0.08f * Mathf.PerlinNoise(x * 0.15f, y * 0.15f);              // 紙のむら
                c.a = 1f;
                px[y * w + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        boxSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), h);
        return boxSprite;
    }
}
