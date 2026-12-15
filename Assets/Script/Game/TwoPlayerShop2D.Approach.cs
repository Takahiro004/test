using UnityEngine;

// 妨害が近づいてくる影(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「近づいてくる影」)
// 子ども(kidTimes)・おばあさん(grannyTimes)が出てくる approachShadowTime 秒前から、袋の画面のはし(来る側)に、
// その人の形の黒い影が少しずつ大きく・濃く、画面の中へのぞいてくる。出てくる時刻になったら影は消えて、本人が出てくる。
//  - 子ども: 1P・2P の両方の画面の右のはし(2人の袋に入れに来るので)。影は approachKidShadow(初め OFF。子どもは擬音だけ)
//  - おばあさん: 来る人の画面だけ(1P は左・2P は右のはし)。来る人は影を出し始めるときに決めて、その人の所に本当に来る(grannyPlanned)
//  - 影の濃さ・色 approachShadowColor、どこまで画面の中へのぞくか approachShadowPeek(その人の横幅の割合)
//  - 擬音(approachWords): 同じ間、来る側のはしに、足音の文字(おばあさん approachGrannyWord「コツ」)を
//    ぽん、ぽんと出す。近づくほど、大きく・画面の内側に出る(ApproachWord)。
//    子どもの足音(approachKidWord「タッ」)は、出てきた子どもが歩いている間、子どもについていく(approachKidFollowWords。KidStepWord)。
//    来る前に画面のはしに出すのは approachKidEdgeWords(初め OFF)
//  - 子どものボール(approachKidBall): 同じ間、1P・2P の画面の右のはしから、子どものボールが机の上を転がってきて止まる。
//    子どもが出てきたら、ふっと消える。絵は approachBallSprite(空ならスクリプトで描いたボール GetApproachBallSprite)
public partial class TwoPlayerShop2D
{
    readonly SpriteRenderer[] approachKid = new SpriteRenderer[2];   // 0 = 1P の画面・1 = 2P の画面
    SpriteRenderer approachGranny;
    readonly System.Collections.Generic.Dictionary<int, Player> grannyPlanned = new System.Collections.Generic.Dictionary<int, Player>();   // おばあさんが来る人(grannyTimes の番号ごと)

    // LateUpdate から毎フレーム(UpdateKid・UpdateGranny より前)
    void UpdateApproachShadows()
    {
        float T = Mathf.Max(0.5f, approachShadowTime);
        bool can = (approachShadow || approachWords) && !shooterOn && !InEntry && timeLeft >= 0f && !IsTimeUp && !liftStarted && p1 != null && p2 != null;

        // 子ども
        float kidK = -1f;
        if (can && kidEnabled && kidTimes != null && !kidRunning)
            for (int i = 0; i < kidTimes.Length; i++)
                if (!kidDone.Contains(i) && timeLeft > kidTimes[i] && timeLeft <= kidTimes[i] + T)
                    kidK = Mathf.Max(kidK, 1f - (timeLeft - kidTimes[i]) / T);
        ShowKidShadow(0, p1, approachKidShadow ? kidK : -1f);
        ShowKidShadow(1, p2, approachKidShadow ? kidK : -1f);
        ShowKidBall(0, p1, approachKidBall ? kidK : -1f);
        ShowKidBall(1, p2, approachKidBall ? kidK : -1f);
        // 子どもの擬音(1P・2P の両方の右のはし)
        if (approachWords && approachKidEdgeWords && kidK >= 0f)
        {
            kidWordTimer -= Time.deltaTime;
            if (kidWordTimer <= 0f)
            {
                kidWordTimer = Mathf.Max(0.05f, approachKidWordInterval);
                kidWordStep++;
                StartCoroutine(ApproachWord(p1, 1f, kidK, approachKidWord, approachKidWordColor, kidWordStep, false));
                StartCoroutine(ApproachWord(p2, 1f, kidK, approachKidWord, approachKidWordColor, kidWordStep, false));
            }
        }
        else kidWordTimer = 0f;

        // おばあさん
        float grannyK = -1f;
        Player target = null;
        if (can && grannyEnabled && grannyTimes != null && !grannyRunning)
            for (int i = 0; i < grannyTimes.Length; i++)
            {
                if (grannyDone.Contains(i) || timeLeft <= grannyTimes[i] || timeLeft > grannyTimes[i] + T) continue;
                if (!grannyPlanned.TryGetValue(i, out target) || target == null) target = grannyPlanned[i] = GrannyTarget();
                grannyK = 1f - (timeLeft - grannyTimes[i]) / T;
                break;
            }
        ShowGrannyShadow(target, approachShadow ? grannyK : -1f);
        // おばあさんの擬音(来る人の画面の、来る側のはし)
        if (approachWords && grannyK >= 0f && target != null)
        {
            grannyWordTimer -= Time.deltaTime;
            if (grannyWordTimer <= 0f)
            {
                grannyWordTimer = Mathf.Max(0.05f, approachGrannyWordInterval);
                grannyWordStep++;
                StartCoroutine(ApproachWord(target, target == p1 ? -1f : 1f, grannyK, approachGrannyWord, approachGrannyWordColor, grannyWordStep, true));
            }
        }
        else grannyWordTimer = 0f;
    }

    // ---------- 子どものボール ----------
    readonly SpriteRenderer[] approachBall = new SpriteRenderer[2];
    readonly float[] approachBallAlpha = new float[2];
    static Sprite approachBallDefault;

    void ShowKidBall(int idx, Player p, float k)
    {
        var sr = approachBall[idx];
        if (k < 0f || p == null)
        {
            // 子どもが出てきたら(窓が終わったら)、ふっと消える
            if (sr != null && sr.gameObject.activeSelf)
            {
                approachBallAlpha[idx] -= Time.deltaTime / 0.4f;
                var c = sr.color; c.a = Mathf.Clamp01(approachBallAlpha[idx]); sr.color = c;
                if (approachBallAlpha[idx] <= 0f) sr.gameObject.SetActive(false);
            }
            return;
        }
        if (sr == null)
        {
            sr = approachBall[idx] = new GameObject("KidBall").AddComponent<SpriteRenderer>();
            sr.sprite = approachBallSprite != null ? approachBallSprite : GetApproachBallSprite();
        }
        sr.gameObject.SetActive(true);
        SetLayer(sr.gameObject, p.layer);
        sr.sortingOrder = 1790;   // 袋の手前
        approachBallAlpha[idx] = 1f;
        sr.color = Color.white;
        Vector2 view = PlayerViewSize();
        float d = view.x * Mathf.Clamp(approachBallSize, 0.02f, 0.5f);
        float s = d / Mathf.Max(0.01f, sr.sprite.bounds.size.x);
        sr.transform.localScale = new Vector3(s, s, 1f);
        // 右のはしの外から、だんだん遅くなりながら転がってきて止まる
        float e = 1f - (1f - k) * (1f - k) * (1f - k);
        float startX = view.x / 2f + d;
        float stopX = view.x / 2f - view.x * Mathf.Clamp01(approachBallStop);
        float x = Mathf.Lerp(startX, stopX, e);
        // 小さく弾む(だんだん低く)
        float bounce = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 5f)) * d * 0.5f * (1f - e);
        sr.transform.position = new Vector3(x, BagFloorY + d / 2f + bounce, -0.05f);
        // 転がった長さだけ回る(左へ転がるので反時計回り)
        sr.transform.rotation = Quaternion.Euler(0f, 0f, (startX - x) / (d / 2f) * Mathf.Rad2Deg);
    }

    // スクリプトで描くボール(赤と黄の2色 + 白い帯 + 光)
    static Sprite GetApproachBallSprite()
    {
        if (approachBallDefault != null) return approachBallDefault;
        const int N = 128;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[N * N];
        float r = N / 2f - 1.5f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = x + 0.5f - N / 2f, dy = y + 0.5f - N / 2f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(r - dist + 0.5f);
                // 斜めの帯で色を分ける(回ると分かるように)
                float band = (dx + dy * 0.4f) / r;
                Color c = band > 0.18f ? new Color(0.95f, 0.2f, 0.2f) : band < -0.18f ? new Color(1f, 0.82f, 0.15f) : Color.white;
                if (dist > r - 5f) c = new Color(0.35f, 0.1f, 0.1f);   // ふち
                // 左上に光
                float hx = dx + r * 0.35f, hy = dy - r * 0.35f;
                float hl = Mathf.Clamp01(1f - Mathf.Sqrt(hx * hx + hy * hy) / (r * 0.3f));
                c = Color.Lerp(c, Color.white, hl * 0.7f);
                // 右下を少し暗く
                c *= Mathf.Lerp(1f, 0.8f, Mathf.Clamp01((dx - dy) / (2f * r) + 0.3f));
                c.a = a;
                px[y * N + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply();
        approachBallDefault = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        return approachBallDefault;
    }

    float kidWordTimer, grannyWordTimer, kidStepTimer;

    // 歩いている子どもについていく足音の文字(1つ)。1歩ごとに子どもの前と後ろに互い違いに、頭の横あたりに、ぽんと出て消える。
    // 子どもが別の画面へ行ったら消す
    System.Collections.IEnumerator KidStepWord(SpriteRenderer kid, bool walkingLeft, int step)
    {
        if (kid == null || string.IsNullOrEmpty(approachKidWord)) yield break;
        int layer = kid.gameObject.layer;
        float h = KidHeight(layer);
        float back = (walkingLeft ? 1f : -1f) * (step % 2 == 0 ? 1f : -1f);   // 偶数の歩は後ろ・奇数の歩は前
        Vector3 offset = new Vector3(back * h * Random.Range(0.25f, 0.4f), h * (step % 2 == 0 ? 0.25f : 0.1f), -0.1f);
        float size = HudTextSize * Mathf.Max(0.1f, approachWordSize) * (layer == layerShop ? 0.8f : 1f);
        float rot = back * Random.Range(5f, 15f);
        var tm = MakeText("KidStepWord", null, layer, approachKidWord, approachKidWordColor, kid.sortingOrder + 5);
        tm.fontStyle = FontStyle.Bold;
        var outline = MakeText("Outline", tm.transform, layer, approachKidWord, new Color(0f, 0f, 0f, 0.6f), kid.sortingOrder + 4);
        outline.fontStyle = FontStyle.Bold;
        const float life = 0.5f;
        for (float t = 0f; t < life; t += Time.deltaTime)
        {
            if (kid == null || kid.gameObject.layer != layer) break;
            float u = t / life;
            float pop = 0.7f + 0.5f * Mathf.Min(1f, u * 5f);
            SetTextSize(tm, size * pop);
            SetTextSize(outline, size * pop);
            tm.transform.position = kid.transform.position + offset + Vector3.up * u * h * 0.05f;
            tm.transform.rotation = Quaternion.Euler(0f, 0f, rot);
            outline.transform.localPosition = new Vector3(0.04f, -0.04f, 0.01f);
            float a = 1f - Mathf.Max(0f, u - 0.6f) / 0.4f;
            var c = approachKidWordColor; c.a *= a; tm.color = c;
            outline.color = new Color(0f, 0f, 0f, 0.6f * a);
            yield return null;
        }
        Destroy(tm.gameObject);
    }
    int kidWordStep, grannyWordStep;

    // 足音の文字を1つ、ぽんと出して消す。side = 来る側(-1 左・1 右)。k = 近づき具合(0 → 1)。step = 何歩目(上下に互い違いにする)
    System.Collections.IEnumerator ApproachWord(Player p, float side, float k, string word, Color color, int step, bool granny)
    {
        if (p == null || string.IsNullOrEmpty(word)) yield break;
        Vector2 view = PlayerViewSize();
        float e = 1f - (1f - k) * (1f - k);
        // 横: はしから、近づくほど内側へ
        float x = side * (view.x / 2f - view.x * Mathf.Lerp(0.1f, 0.28f, e));
        // 縦: 子どもは頭の高さのあたり・おばあさんは体の真ん中あたり。1歩ごとに上下に互い違い
        float baseY = granny ? -view.y / 2f + view.y * (grannyBottom + Mathf.Max(0.05f, grannyHeight) * 0.45f) + CameraYOfLayer(p.layer)
                             : KidY(p.layer);
        float y = baseY + (step % 2 == 0 ? 1f : -1f) * view.y * 0.03f;
        float size = HudTextSize * Mathf.Max(0.1f, approachWordSize) * Mathf.Lerp(0.7f, 1.3f, e);
        float rot = side * Random.Range(5f, 15f);
        var tm = MakeText("ApproachWord", null, p.layer, word, color, 1860);
        tm.fontStyle = FontStyle.Bold;
        var back = MakeText("Outline", tm.transform, p.layer, word, new Color(0f, 0f, 0f, 0.6f), 1859);   // 読みやすいように、右下に黒いふち
        back.fontStyle = FontStyle.Bold;
        const float life = 0.55f;
        for (float t = 0f; t < life; t += Time.deltaTime)
        {
            float u = t / life;
            float pop = 0.7f + 0.5f * Mathf.Min(1f, u * 5f);   // ぽんと大きくなる
            SetTextSize(tm, size * pop);
            SetTextSize(back, size * pop);
            tm.transform.position = new Vector3(x, y + u * view.y * 0.01f, -0.1f);
            tm.transform.rotation = Quaternion.Euler(0f, 0f, rot);
            back.transform.localPosition = new Vector3(0.04f, -0.04f, 0.01f);
            float a = 1f - Mathf.Max(0f, u - 0.6f) / 0.4f;
            var c = color; c.a *= a; tm.color = c;
            back.color = new Color(0f, 0f, 0f, 0.6f * a);
            yield return null;
        }
        Destroy(tm.gameObject);
    }

    // 影の色(k = 0 → 1 で、だんだん濃く)
    Color ApproachColor(float k)
    {
        var c = approachShadowColor;
        c.a *= Mathf.Clamp01(k * 2.5f);
        return c;
    }

    void ShowKidShadow(int idx, Player p, float k)
    {
        var sr = approachKid[idx];
        if (k < 0f || p == null) { if (sr != null) sr.gameObject.SetActive(false); return; }
        if (sr == null) { sr = approachKid[idx] = MakeKid(); sr.name = "KidShadow"; }
        sr.gameObject.SetActive(true);
        SetLayer(sr.gameObject, p.layer);
        sr.sortingOrder = 1790;
        KidFrame(sr, false);                   // 歩くコマ
        sr.flipX = kidSpriteFacesRight;        // 左向き(右から来る)
        float e = 1f - (1f - k) * (1f - k);    // はじめ速く、あとゆっくり
        float grow = Mathf.Lerp(0.7f, 1f, e);  // 近づくほど大きく
        float h = KidHeight(p.layer);
        float w = h * sr.sprite.bounds.size.x / Mathf.Max(0.01f, sr.sprite.bounds.size.y) * grow;
        float x = PlayerViewSize().x / 2f + w / 2f - w * Mathf.Clamp01(approachShadowPeek) * e;
        PlaceKid(sr, null, p.layer, x, Time.time);
        sr.transform.localScale *= grow;
        sr.color = ApproachColor(k);
    }

    void ShowGrannyShadow(Player p, float k)
    {
        if (k < 0f || p == null) { if (approachGranny != null) approachGranny.gameObject.SetActive(false); return; }
        if (approachGranny == null)
        {
            approachGranny = MakeGrannyBody("GrannyShadow", p.layer);
            if (approachGranny.sprite == null) { Destroy(approachGranny.gameObject); approachGranny = null; return; }
        }
        var sr = approachGranny;
        sr.gameObject.SetActive(true);
        SetLayer(sr.gameObject, p.layer);
        sr.sortingOrder = 1790;
        float side = p == p1 ? -1f : 1f;       // 1P は左・2P は右から来る
        float e = 1f - (1f - k) * (1f - k);
        float grow = Mathf.Lerp(0.7f, 1f, e);
        float h = GrannyHeight;
        float w = h * sr.sprite.bounds.size.x / Mathf.Max(0.01f, sr.sprite.bounds.size.y) * grow;
        float x = side * (PlayerViewSize().x / 2f + w / 2f - w * Mathf.Clamp01(approachShadowPeek) * e);
        PlaceGrannyBody(sr, x, Time.time, 0.4f);   // 歩いて弾む
        sr.transform.localScale *= grow;
        sr.transform.position -= new Vector3(0f, h * (1f - grow) / 2f, 0f);   // 足もと(下のはし)の高さはそのまま
        sr.color = ApproachColor(k);
    }
}
