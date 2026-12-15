using UnityEngine;

// 妨害が近づいてくる影(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「近づいてくる影」)
// 子ども(kidTimes)・おばあさん(grannyTimes)が出てくる approachShadowTime 秒前から、袋の画面のはし(来る側)に、
// その人の形の黒い影が少しずつ大きく・濃く、画面の中へのぞいてくる。出てくる時刻になったら影は消えて、本人が出てくる。
//  - 子ども: 最初に出てくる人の画面だけ(右から来るなら 2P の画面の右のはし・左から来るなら 1P の画面の左のはし。どちらから来るかは
//    kidRandomSide ならランダムで、知らせを出し始めるときに決める kidPlannedDir)。影は approachKidShadow(初め OFF。子どもは擬音だけ)
//  - おばあさん: 来る人の画面だけ(1P は左・2P は右のはし)。来る人は影を出し始めるときに決めて、その人の所に本当に来る(grannyPlanned)。
//    影か、子どもと同じ警告マーク(顔はおばあさん approachGrannyWarningFace。空ならスクリプトで描いた顔 GetGrannyFaceSprite)かを approachGrannyIcon で切りかえる
//  - 影の濃さ・色 approachShadowColor、どこまで画面の中へのぞくか approachShadowPeek(その人の横幅の割合)
//  - 擬音(approachWords): 同じ間、来る側のはしに、足音の文字(おばあさん approachGrannyWord「コツ」)を
//    ぽん、ぽんと出す。近づくほど、大きく・画面の内側に出る(ApproachWord)。
//    子どもの足音(approachKidWord「タッ」)は、出てきた子どもが歩いている間、子どもについていく(approachKidFollowWords。KidStepWord)。
//    来る前に画面のはしに出すのは approachKidEdgeWords(初め OFF)
//  - 子どもの警告マーク(approachKidWarning): 同じ間、その画面の来る側のはし(子どもが歩く高さ)に、子どもの顔と「!」の丸いマークを出して点滅させる。
//    近づくほど点滅が速くなる。内側に、子どもが歩いてくる向きの矢印「<<<」(左から来るなら「>>>」)が流れる。子どもが出てきたら消える。
//    顔の絵は approachKidWarningFace(空ならスクリプトで描いた、帽子の子どもの顔 GetKidFaceSprite)。大きさ approachKidWarningSize
//  - 子どものボール(approachKidBallOn。初め OFF。警告マークに変えた): 同じ間、その画面の来る側のはしから、子どものボールが机の上を転がってきて止まる。
//    子どもが出てきたら、ふっと消える。絵は approachBallSprite(空ならスクリプトで描いたボール GetApproachBallSprite)
public partial class TwoPlayerShop2D
{
    readonly SpriteRenderer[] approachKid = new SpriteRenderer[2];   // 0 = 1P の画面・1 = 2P の画面
    SpriteRenderer approachGranny;
    // 子どもがどちらから来るか(kidTimes の番号ごと。1 = 右から(2P の画面から)・-1 = 左から(1P の画面から))。知らせを出し始めるときに決める
    readonly System.Collections.Generic.Dictionary<int, float> kidPlannedDir = new System.Collections.Generic.Dictionary<int, float>();
    float RandomKidDir() => !kidRandomSide || Random.value < 0.5f ? 1f : -1f;
    float KidPlannedDir(int i)
    {
        if (!kidPlannedDir.TryGetValue(i, out float dir)) dir = kidPlannedDir[i] = RandomKidDir();
        return dir;
    }

    readonly System.Collections.Generic.Dictionary<int, Player> grannyPlanned = new System.Collections.Generic.Dictionary<int, Player>();   // おばあさんが来る人(grannyTimes の番号ごと)

    // LateUpdate から毎フレーム(UpdateKid・UpdateGranny より前)
    void UpdateApproachShadows()
    {
        float T = Mathf.Max(0.5f, approachShadowTime);
        bool can = (approachShadow || approachWords || approachKidWarning || approachGrannyIcon || approachKidShadow || approachKidBallOn) && !shooterOn && !InEntry && timeLeft >= 0f && !IsTimeUp && !liftStarted && p1 != null && p2 != null;

        // 子ども
        float kidK = -1f, kidDir = 1f;
        if (can && kidEnabled && kidTimes != null && !kidRunning)
            for (int i = 0; i < kidTimes.Length; i++)
                if (!kidDone.Contains(i) && timeLeft > kidTimes[i] && timeLeft <= kidTimes[i] + T)
                {
                    kidK = 1f - (timeLeft - kidTimes[i]) / T;
                    kidDir = KidPlannedDir(i);
                    break;
                }
        // 知らせは、子どもが最初に出てくる人の画面だけ(右から来るなら 2P の画面の右のはし・左から来るなら 1P の画面の左のはし)
        int kidIdx = kidDir > 0f ? 1 : 0;
        Player kidFirst = kidDir > 0f ? p2 : p1;
        for (int idx = 0; idx < 2; idx++)
        {
            Player p = idx == 0 ? p1 : p2;
            float k = idx == kidIdx ? kidK : -1f;
            ShowKidShadow(idx, p, approachKidShadow ? k : -1f, kidDir);
            ShowKidBall(idx, p, approachKidBallOn ? k : -1f, kidDir);
            ShowKidWarning(idx, p, approachKidWarning ? k : -1f, kidDir);
        }
        // 子どもの擬音(最初に出てくる人の画面の、来る側のはし)
        if (approachWords && approachKidEdgeWords && kidK >= 0f)
        {
            kidWordTimer -= Time.deltaTime;
            if (kidWordTimer <= 0f)
            {
                kidWordTimer = Mathf.Max(0.05f, approachKidWordInterval);
                kidWordStep++;
                StartCoroutine(ApproachWord(kidFirst, kidDir, kidK, approachKidWord, approachKidWordColor, kidWordStep, false));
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
        ShowGrannyShadow(target, approachShadow && !approachGrannyIcon ? grannyK : -1f);
        // 影の代わりに警告マーク(approachGrannyIcon)
        for (int idx = 0; idx < 2; idx++)
        {
            Player p = idx == 0 ? p1 : p2;
            float k = approachGrannyIcon && target == p ? grannyK : -1f;
            ShowWarningMark(grannyWarnings, idx, p, k, p == p1 ? -1f : 1f,
                approachGrannyWarningFace != null ? approachGrannyWarningFace : GetGrannyFaceSprite(), "GrannyWarning");
        }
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

    // ---------- 子どもの警告マーク ----------
    class KidWarning
    {
        public Transform root, arrows;
        public SpriteRenderer glow, ring, inner, face, badge;
        public TextMesh mark;
        public SpriteRenderer[] chevrons;
        public float phase;
    }
    readonly KidWarning[] kidWarnings = new KidWarning[2];
    readonly KidWarning[] grannyWarnings = new KidWarning[2];   // おばあさんの警告マーク(approachGrannyIcon)
    static Sprite kidFaceDefault, grannyFaceDefault, softGlowSprite, chevronSprite;

    KidWarning BuildKidWarning(int layer, Sprite face, string objName)
    {
        var w = new KidWarning();
        w.root = new GameObject(objName).transform;
        SpriteRenderer Part(string n, Sprite sp, int order, Transform parent)
        {
            var sr = new GameObject(n).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.sprite = sp;
            sr.sortingOrder = order;
            return sr;
        }
        // 大きさ 1 = マークの直径。中の部品は root の大きさで一緒に変わる
        w.glow = Part("Glow", GetSoftGlowSprite(), 1810, w.root);
        w.ring = Part("Ring", GetTimerCircleSprite(), 1811, w.root);
        w.inner = Part("Inner", GetTimerCircleSprite(), 1812, w.root);
        w.face = Part("Face", face, 1813, w.root);
        w.badge = Part("Badge", GetTimerCircleSprite(), 1814, w.root);
        w.mark = MakeText("Mark", w.badge.transform, layer, "!", Color.white, 1815);
        w.mark.fontStyle = FontStyle.Bold;
        w.arrows = new GameObject("Arrows").transform;
        w.arrows.SetParent(w.root, false);
        w.chevrons = new SpriteRenderer[3];
        for (int i = 0; i < 3; i++) w.chevrons[i] = Part($"Arrow{i}", GetChevronSprite(), 1811, w.arrows);
        w.ring.color = new Color(0.9f, 0.15f, 0.15f);
        w.inner.color = Color.white;
        w.badge.color = new Color(0.9f, 0.15f, 0.15f);
        SetLayer(w.root.gameObject, layer);
        return w;
    }

    static void SetSpriteSize(SpriteRenderer sr, float d, Vector2 localPos)
    {
        float k = d / Mathf.Max(0.01f, Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y));
        sr.transform.localScale = new Vector3(k, k, 1f);
        sr.transform.localPosition = new Vector3(localPos.x, localPos.y, sr.transform.localPosition.z);
    }

    // side = 来る側(1 = 右のはし・-1 = 左のはし)
    void ShowKidWarning(int idx, Player p, float k, float side)
        => ShowWarningMark(kidWarnings, idx, p, k, side, approachKidWarningFace != null ? approachKidWarningFace : GetKidFaceSprite(), "KidWarning");

    // 警告マーク(子ども・おばあさん共通)。高さは子どもが出てくる頭のあたり
    void ShowWarningMark(KidWarning[] list, int idx, Player p, float k, float side, Sprite face, string objName)
    {
        var w = list[idx];
        if (k < 0f || p == null) { if (w != null) w.root.gameObject.SetActive(false); return; }
        if (w == null) w = list[idx] = BuildKidWarning(p.layer, face, objName);
        if (w.face.sprite != face) w.face.sprite = face;
        if (!w.root.gameObject.activeSelf) w.phase = 0f;
        w.root.gameObject.SetActive(true);
        SetLayer(w.root.gameObject, p.layer);

        Vector2 view = PlayerViewSize();
        float d = view.x * Mathf.Clamp(approachKidWarningSize, 0.05f, 0.6f);
        // 点滅: 近づくほど速く(1秒に 1.5 回 → 5 回)
        w.phase += Time.deltaTime * Mathf.Lerp(1.5f, 5f, k) * Mathf.PI * 2f;
        float blink = 0.5f + 0.5f * Mathf.Sin(w.phase);
        float appear = Mathf.Min(1f, k * 8f);                           // 出始めは、ぽんと大きくなる
        float pop = (appear < 1f ? Mathf.Lerp(0.3f, 1.15f, appear) : 1f) * (1f + 0.08f * blink);
        float x = side * (view.x / 2f - d * 0.62f);
        float y = KidY(p.layer) + KidHeight(p.layer) * 0.25f;           // 子どもの頭のあたり(出てくる高さ)
        w.root.position = new Vector3(x, y, -0.1f);
        w.root.localScale = Vector3.one * pop;

        SetSpriteSize(w.glow, d * 1.6f, Vector2.zero);
        var gc = new Color(1f, 0.85f, 0.2f, 0.35f + 0.55f * blink); w.glow.color = gc;
        SetSpriteSize(w.ring, d, Vector2.zero);
        SetSpriteSize(w.inner, d * 0.86f, Vector2.zero);
        if (w.face.sprite != null) SetSpriteSize(w.face, d * 0.62f, new Vector2(0f, -d * 0.03f));
        Vector2 bp = new Vector2(-d * 0.36f, d * 0.36f);                 // 左上の「!」
        SetSpriteSize(w.badge, d * 0.34f, bp);
        w.mark.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        SetTextSize(w.mark, d * 0.04f / Mathf.Max(0.0001f, w.badge.transform.localScale.x));   // 「!」の高さ ≒ マークの 1/4
        w.mark.transform.localScale = Vector3.one;

        // 矢印「<<<」: マークの内側(右から来るなら左)に、子どもが歩く向きへ流れる
        float step = d * 0.28f;
        float flow = (Time.time * 1.5f) % 1f;
        for (int i = 0; i < w.chevrons.Length; i++)
        {
            float t = (i + flow) / w.chevrons.Length;                    // 0(マークの近く) → 1(遠く)
            SetSpriteSize(w.chevrons[i], d * 0.26f, new Vector2(-side * (d * 0.62f + t * step * w.chevrons.Length), 0f));
            w.chevrons[i].flipX = side < 0f;   // 左から来るときは「>」
            w.chevrons[i].color = new Color(0.9f, 0.15f, 0.15f, Mathf.Sin(t * Mathf.PI));   // 両はしで消える
        }
    }

    // 帽子の子どもの顔(警告マークの中の絵)
    static Sprite GetKidFaceSprite()
    {
        if (kidFaceDefault != null) return kidFaceDefault;
        const int N = 128;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        float c = N * 0.44f, cyy = N / 2f, r = N * 0.4f;   // 顔は少し左(右につばが出るので)
        Color skin = new Color(1f, 0.85f, 0.71f), line = new Color(0.47f, 0.31f, 0.24f), cap = new Color(0.24f, 0.47f, 0.86f);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = x + 0.5f - c, dy = y + 0.5f - cyy;   // dy は上が +
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                Color col = new Color(0f, 0f, 0f, 0f);
                if (dist <= r)
                {
                    col = dist > r - 3f ? line : skin;
                    // 帽子: 上半分 + 右へのつば
                    if (dy > r * 0.1f && dist <= r - 1f) col = cap;
                    // 目
                    foreach (float ex in new[] { -0.35f, 0.35f })
                    {
                        float ox = (dx - ex * r) / (r * 0.07f), oy = (dy + r * 0.15f) / (r * 0.1f);
                        if (ox * ox + oy * oy <= 1f) col = new Color(0.16f, 0.12f, 0.12f);
                        // ほっぺ
                        float hx = (dx - ex * 1.55f * r) / (r * 0.12f), hy = (dy + r * 0.35f) / (r * 0.07f);
                        if (hx * hx + hy * hy <= 1f && dy < r * 0.1f) col = new Color(1f, 0.63f, 0.63f);
                    }
                    // 口(にっこり)
                    float mx = dx / (r * 0.35f), my = (dy + r * 0.3f) / (r * 0.25f);
                    float md = mx * mx + my * my;
                    if (md <= 1f && md >= 0.6f && dy < -r * 0.3f) col = new Color(0.63f, 0.16f, 0.16f);
                }
                // つば(顔の右へ出る)
                if (dy > r * 0.1f && dy < r * 0.3f && dx > -r * 0.2f && dx < r * 1.35f) col = cap;
                px[y * N + x] = col;
            }
        tex.SetPixels32(px);
        tex.Apply();
        return kidFaceDefault = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
    }

    // おばあさんの顔(白髪のおだんご・丸めがね。警告マークの中の絵)
    static Sprite GetGrannyFaceSprite()
    {
        if (grannyFaceDefault != null) return grannyFaceDefault;
        const int N = 128;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        float c = N / 2f, cy = N * 0.44f, r = N * 0.38f;
        Color skin = new Color(1f, 0.85f, 0.72f), line = new Color(0.47f, 0.31f, 0.24f);
        Color hair = new Color(0.86f, 0.86f, 0.9f), hairDark = new Color(0.62f, 0.62f, 0.68f), glass = new Color(0.35f, 0.25f, 0.2f);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = x + 0.5f - c, dy = y + 0.5f - cy;    // dy は上が +
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                Color col = new Color(0f, 0f, 0f, 0f);
                // おだんご(頭の上)
                float bx = dx / (r * 0.42f), by = (dy - r * 1.05f) / (r * 0.34f);
                if (bx * bx + by * by <= 1f) col = bx * bx + by * by > 0.75f ? hairDark : hair;
                if (dist <= r)
                {
                    col = dist > r - 3f ? line : skin;
                    // 白髪(上の方。おでこを少し見せる)
                    if (dy > r * 0.2f + Mathf.Abs(dx) * 0.15f && dist <= r - 1f) col = hair;
                    if (dy > r * 0.2f + Mathf.Abs(dx) * 0.15f && dist > r - 3f) col = hairDark;
                    // 丸めがね(ふち)と目
                    foreach (float ex in new[] { -0.38f, 0.38f })
                    {
                        float gx = dx - ex * r, gy = dy + r * 0.05f;
                        float gd = Mathf.Sqrt(gx * gx + gy * gy);
                        if (gd <= r * 0.24f && gd >= r * 0.18f) col = glass;
                        float ox = gx / (r * 0.05f), oy = gy / (r * 0.07f);
                        if (ox * ox + oy * oy <= 1f) col = new Color(0.16f, 0.12f, 0.12f);
                        // ほっぺ
                        float hx = (dx - ex * 1.45f * r) / (r * 0.12f), hy = (dy + r * 0.35f) / (r * 0.07f);
                        if (hx * hx + hy * hy <= 1f) col = new Color(1f, 0.63f, 0.63f);
                    }
                    // めがねのつなぎ
                    if (Mathf.Abs(dx) < r * 0.14f && Mathf.Abs(dy + r * 0.05f) < r * 0.025f) col = glass;
                    // 口(にっこり)
                    float mx = dx / (r * 0.28f), my = (dy + r * 0.38f) / (r * 0.2f);
                    float md = mx * mx + my * my;
                    if (md <= 1f && md >= 0.55f && dy < -r * 0.38f) col = new Color(0.63f, 0.16f, 0.16f);
                }
                px[y * N + x] = col;
            }
        tex.SetPixels32(px);
        tex.Apply();
        return grannyFaceDefault = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
    }

    // ふんわりした光(真ん中が濃く、外へ向かって消える丸)
    static Sprite GetSoftGlowSprite()
    {
        if (softGlowSprite != null) return softGlowSprite;
        const int N = 128;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * N + x] = new Color(1f, 1f, 1f, a * a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return softGlowSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
    }

    // 左向きの矢印「<」(白。色は SpriteRenderer で付ける)
    static Sprite GetChevronSprite()
    {
        if (chevronSprite != null) return chevronSprite;
        const int N = 64;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, v = (y + 0.5f) / N * 2f - 1f;   // u: 0 左 → 1 右・v: -1 下 → 1 上
                // 「<」の太い線: 先(左)は u = 0.2、上下のはしは u = 0.8。太さ 0.25
                float edge = 0.2f + 0.6f * Mathf.Abs(v);
                bool on = u >= edge && u <= edge + 0.3f && Mathf.Abs(v) <= 0.95f;
                px[y * N + x] = on ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0f);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return chevronSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
    }

    // ---------- 子どものボール ----------
    readonly SpriteRenderer[] approachBall = new SpriteRenderer[2];
    readonly float[] approachBallAlpha = new float[2];
    static Sprite approachBallDefault;

    void ShowKidBall(int idx, Player p, float k, float side)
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
        float startX = side * (view.x / 2f + d);
        float stopX = side * (view.x / 2f - view.x * Mathf.Clamp01(approachBallStop));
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

    void ShowKidShadow(int idx, Player p, float k, float side)
    {
        var sr = approachKid[idx];
        if (k < 0f || p == null) { if (sr != null) sr.gameObject.SetActive(false); return; }
        if (sr == null) { sr = approachKid[idx] = MakeKid(); sr.name = "KidShadow"; }
        sr.gameObject.SetActive(true);
        SetLayer(sr.gameObject, p.layer);
        sr.sortingOrder = 1790;
        KidFrame(sr, false);                   // 歩くコマ
        sr.flipX = side > 0f ? kidSpriteFacesRight : !kidSpriteFacesRight;   // 来る側から内側を向く
        float e = 1f - (1f - k) * (1f - k);    // はじめ速く、あとゆっくり
        float grow = Mathf.Lerp(0.7f, 1f, e);  // 近づくほど大きく
        float h = KidHeight(p.layer);
        float w = h * sr.sprite.bounds.size.x / Mathf.Max(0.01f, sr.sprite.bounds.size.y) * grow;
        float x = side * (PlayerViewSize().x / 2f + w / 2f - w * Mathf.Clamp01(approachShadowPeek) * e);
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
