using System.Collections;
using UnityEngine;

// 勝ち負けが決まったときの演出(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「タイムアップ」→ Result Confetti / Result Gloom)
//  - 勝った人の画面: 画面の下から、紙吹雪が上へ飛び出す(resultConfettiBursts 回。resultConfettiInterval 秒おき)。ひらひら回りながら落ちてくる
//  - 負けた人の画面: マンガの「ガーン」(resultGloom)。画面の上のはしから、細い黒いたて線(先がとがる)がたくさん下へ伸びてきて、
//    画面の色が明るい灰色(resultGloomStartColor)から暗い灰色(resultGloomEndColor)へだんだん暗くなる。負けの文字はこい紺色
//  - 引き分けのときは、どちらも出さない
//  - どちらも勝ち負けの文字(3002)より奥・画面の色(3000)より手前(3001)。絵はスクリプトで描く(GetGloomLineSprite)
public partial class TwoPlayerShop2D
{
    static Sprite gloomLineSprite;

    // ShowResultOnPlayerScreen から。root は勝ち負けの表示の入れ物(シーンを読み込み直すと一緒に消える)
    void StartResultFx(Player p, int result, Transform root)
    {
        if (result > 0 && resultConfetti) StartCoroutine(ConfettiRoutine(p, root));
        if (result < 0 && resultGloom) ShowGloom(p, root);
    }

    // ---------- 紙吹雪(勝ち) ----------
    class ConfettiPiece
    {
        public Transform tr;
        public Vector2 pos, vel;
        public float w, h, angle, spin, flip, flipSpeed, sway;
    }

    IEnumerator ConfettiRoutine(Player p, Transform root)
    {
        Vector2 view = PlayerViewSize();
        float cy = CameraFollowY;
        float bottom = cy - view.y / 2f, top = cy + view.y / 2f;
        float g = view.y * 1.3f;                 // 重力
        float fallMax = view.y * 0.22f;          // ひらひら落ちる速さの上限
        var pieces = new System.Collections.Generic.List<ConfettiPiece>();
        Color[] colors =
        {
            new Color(1f, 0.25f, 0.3f), new Color(1f, 0.6f, 0.1f), new Color(1f, 0.9f, 0.2f), new Color(0.3f, 0.85f, 0.35f),
            new Color(0.25f, 0.6f, 1f), new Color(0.65f, 0.4f, 1f), new Color(1f, 0.5f, 0.8f), Color.white,
        };
        int bursts = Mathf.Max(1, resultConfettiBursts);
        float nextBurst = 0f;
        int burstDone = 0;
        for (float time = 0f; burstDone < bursts || pieces.Count > 0; time += Time.deltaTime)
        {
            if (root == null) yield break;
            // 画面の下から、まとめて上へ飛び出させる
            if (burstDone < bursts && time >= nextBurst)
            {
                burstDone++;
                nextBurst += Mathf.Max(0.1f, resultConfettiInterval);
                int n = Mathf.Max(1, resultConfettiCount);
                for (int i = 0; i < n; i++)
                {
                    float w = view.x * 0.024f * Random.Range(0.8f, 1.3f);
                    var c = new ConfettiPiece
                    {
                        tr = MakeBagPart("Confetti", root, p.layer, colors[Random.Range(0, colors.Length)], 3001, false),
                        pos = new Vector2(Random.Range(-view.x * 0.48f, view.x * 0.48f), bottom - view.y * 0.03f),
                        vel = new Vector2(Random.Range(-view.x * 0.35f, view.x * 0.35f), Random.Range(view.y * 1.15f, view.y * 1.65f)),
                        w = w, h = w * Random.Range(0.45f, 0.7f),
                        angle = Random.Range(0f, 360f), spin = Random.Range(-540f, 540f),
                        flip = Random.Range(0f, 6.3f), flipSpeed = Random.Range(6f, 14f), sway = Random.Range(0f, 6.3f),
                    };
                    pieces.Add(c);
                }
            }
            float dt = Time.deltaTime;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var c = pieces[i];
                if (c.tr == null) { pieces.RemoveAt(i); continue; }
                c.vel.y -= g * dt;
                if (c.vel.y < -fallMax) c.vel.y = -fallMax;                         // 落ちるときはゆっくり(紙なので)
                c.vel.x *= 1f - Mathf.Clamp01(1.2f * dt);                           // 横はだんだん止まる
                float swayX = c.vel.y < 0f ? Mathf.Sin(time * 3f + c.sway) * view.x * 0.06f : 0f;   // 落ちるときは左右にゆれる
                c.pos += new Vector2(c.vel.x + swayX, c.vel.y) * dt;
                c.angle += c.spin * dt;
                c.flip += c.flipSpeed * dt;
                if (c.pos.y < bottom - view.y * 0.1f && c.vel.y < 0f) { Destroy(c.tr.gameObject); pieces.RemoveAt(i); continue; }
                c.tr.position = new Vector3(c.pos.x, Mathf.Min(c.pos.y, top + view.y), -0.3f);
                c.tr.rotation = Quaternion.Euler(0f, 0f, c.angle);
                c.tr.localScale = new Vector3(c.w * Mathf.Max(0.08f, Mathf.Abs(Mathf.Cos(c.flip))), c.h, 1f);   // くるくる裏返る
            }
            yield return null;
        }
    }

    // ---------- ガーン(負け) ----------
    void ShowGloom(Player p, Transform root)
    {
        StartCoroutine(GloomRoutine(p, root));
    }

    class GloomLine
    {
        public SpriteRenderer sr;
        public float x, w, len, delay;
    }

    IEnumerator GloomRoutine(Player p, Transform root)
    {
        Vector2 view = PlayerViewSize();
        float topY = CameraFollowY + view.y / 2f;
        var panel = root.Find("Panel") != null ? root.Find("Panel").GetComponent<SpriteRenderer>() : null;
        var word = root.Find("Result") != null ? root.Find("Result").GetComponent<TextMesh>() : null;
        if (word != null) word.color = new Color(0.1f, 0.12f, 0.25f);   // 明るい灰色の上でも暗い灰色の上でも読めるように、こい紺色

        // 細いたて線を、画面の横いっぱいにばらばらに並べる(長さ・太さ・伸び始める時刻もばらばら)
        var lines = new System.Collections.Generic.List<GloomLine>();
        int n = Mathf.Max(1, resultGloomLines);
        float maxLen = view.y * Mathf.Clamp(resultGloomLength, 0.05f, 1f);
        Sprite sprite = GetGloomLineSprite();
        Vector2 ss = sprite.bounds.size;
        for (int i = 0; i < n; i++)
        {
            var sr = new GameObject("GloomLine").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root, false);
            sr.gameObject.layer = p.layer;
            sr.sprite = sprite;
            sr.sortingOrder = 3001;
            sr.color = resultGloomLineColor;
            float slot = view.x * 1.04f / n;
            lines.Add(new GloomLine
            {
                sr = sr,
                x = -view.x * 0.52f + slot * (i + Random.Range(0.15f, 0.85f)),
                w = view.x * Random.Range(0.006f, 0.016f),
                len = maxLen * Random.Range(0.3f, 1f),
                delay = Random.Range(0f, 0.6f),
            });
        }

        for (float time = 0f; ; time += Time.deltaTime)
        {
            if (root == null) yield break;
            // 画面の色: 明るい灰色 → だんだん暗い灰色
            if (panel != null)
                panel.color = Color.Lerp(resultGloomStartColor, resultGloomEndColor, Mathf.SmoothStep(0f, 1f, time / Mathf.Max(0.1f, resultGloomDarkTime)));
            // たて線: 上のはしから、さっと伸びて、そのあともじわじわ伸びる
            foreach (var l in lines)
            {
                if (l.sr == null) continue;
                float t = time - l.delay;
                float k = t <= 0f ? 0f : t < 0.35f ? 1f - (1f - t / 0.35f) * (1f - t / 0.35f) : 1f + Mathf.Min(0.25f, (t - 0.35f) * 0.06f);
                l.sr.enabled = k > 0f;
                l.sr.transform.localScale = new Vector3(l.w / ss.x, Mathf.Max(0.0001f, l.len * k) / ss.y, 1f);
                l.sr.transform.position = new Vector3(l.x, topY, -0.3f);   // 絵の支点は上のはし
            }
            yield return null;
        }
    }

    // たて線1本の絵(白。上が太くて、下へ行くほど細くなり、先がとがる。支点は上のはしの真ん中)。色をかけて使う
    static Sprite GetGloomLineSprite()
    {
        if (gloomLineSprite != null) return gloomLineSprite;
        const int W = 16, H = 128;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float v = (y + 0.5f) / H;                        // 0 = 下(先) → 1 = 上(根もと)
                float half = W / 2f * 0.9f * Mathf.Pow(v, 0.7f);  // 下へ行くほど細く
                float a = Mathf.Clamp01(half - Mathf.Abs(x + 0.5f - W / 2f) + 0.5f);
                px[y * W + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        gloomLineSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 1f), 100f);
        return gloomLineSprite;
    }
}
