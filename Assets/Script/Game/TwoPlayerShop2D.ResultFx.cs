using System.Collections;
using UnityEngine;

// 勝ち負けが決まったときの演出(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「タイムアップ」→ Result Confetti / Result Gloom)
//  - 勝った人の画面: 画面の下から、紙吹雪が上へ飛び出す(resultConfettiBursts 回。resultConfettiInterval 秒おき)。ひらひら回りながら落ちてくる
//  - 負けた人の画面: 画面の上から、マンガの「ガーン」のような、たて線の入った青い影(resultGloom)が下へ垂れてくる
//  - 引き分けのときは、どちらも出さない
//  - どちらも勝ち負けの文字(3002)より奥・画面の色(3000)より手前(3001)。絵はスクリプトで描く
public partial class TwoPlayerShop2D
{
    static Sprite gloomSprite;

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
        Vector2 view = PlayerViewSize();
        var sr = new GameObject("Gloom").AddComponent<SpriteRenderer>();
        sr.transform.SetParent(root, false);
        sr.gameObject.layer = p.layer;
        sr.sprite = GetGloomSprite();
        sr.sortingOrder = 3001;
        sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(resultGloomAlpha));
        StartCoroutine(GloomRoutine(sr, view));
    }

    // 画面の上のはしから、下へ垂れてくる(上を支点に、縦にのびる)。そのあと、少しだけ上下にゆれる
    IEnumerator GloomRoutine(SpriteRenderer sr, Vector2 view)
    {
        Vector2 ss = sr.sprite.bounds.size;
        float w = view.x * Mathf.Clamp(resultGloomWidth, 0.1f, 1f);
        float h = view.y * Mathf.Clamp(resultGloomHeight, 0.05f, 1f);
        float topY = CameraFollowY + view.y / 2f;
        for (float time = 0f; ; time += Time.deltaTime)
        {
            if (sr == null) yield break;
            float t = Mathf.Clamp01(time / 0.6f);
            float grow = 1f - (1f - t) * (1f - t) * (1f - t);                            // はじめ速く、最後ゆっくり
            float bob = t >= 1f ? 1f + 0.03f * Mathf.Sin((time - 0.6f) * 2.2f) : 1f;     // 垂れたあと、ゆっくりのびちぢみ
            sr.transform.localScale = new Vector3(w / ss.x, h / ss.y * grow * bob, 1f);
            sr.transform.position = new Vector3(0f, topY, -0.3f);   // 絵の支点は上のはし
            yield return null;
        }
    }

    // たて線(こい灰色)の入った、青い影。上のはしは波打ち、下は線ごとに長さがちがって、ぽたっと丸い(上が支点)
    static Sprite GetGloomSprite()
    {
        if (gloomSprite != null) return gloomSprite;
        const int W = 256, H = 256;
        const int lines = 5;
        float[] len = { 0.55f, 0.66f, 0.8f, 0.7f, 0.88f };   // 線の長さ(上から。高さの割合)
        Color blue = new Color(0.63f, 0.77f, 0.97f), dark = new Color(0.26f, 0.26f, 0.28f);
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[W * H];
        float colW = (W - 16f) / lines;            // 線1本ぶんの幅(ピクセル)
        float barW = colW * 0.34f;                 // 線の太さ
        float r = colW * 0.42f;                    // 影の下のはしの丸み
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float d = (H - 1 - y) + 0.5f;      // 上からのピクセル数
                float fx = x + 0.5f;
                // 青い影: 線ごとの、下が丸い四角を合わせる(となりと長さがちがうと、段とくぼみになる)
                float inside = -1e9f;
                for (int i = 0; i < lines; i++)
                {
                    float cx = 8f + colW * (i + 0.5f);
                    float bottom = len[i] * H + colW * 0.25f;
                    // 丸い角の四角(上は絵の外 -H まで続く)までの距離。中なら負
                    float cyb = (bottom - H) / 2f, hh = (bottom + H) / 2f, hw = colW / 2f + 1f;
                    float qx = Mathf.Abs(fx - cx) - hw + r, qy = Mathf.Abs(d - cyb) - hh + r;
                    float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                    float dist = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                    inside = Mathf.Max(inside, -dist);
                }
                float wave = 6f + 4f * Mathf.Sin(fx / W * Mathf.PI * 6f);   // 上のはしの波
                inside = Mathf.Min(inside, d - wave);
                float a = Mathf.Clamp01(inside + 0.5f);
                Color c = new Color(blue.r, blue.g, blue.b, a);
                // こい灰色のたて線
                for (int i = 0; i < lines; i++)
                {
                    float cx = 8f + colW * (i + 0.5f);
                    float bx = barW / 2f - Mathf.Abs(fx - cx), by = Mathf.Min(d - 14f, len[i] * H - d);
                    float ba = Mathf.Clamp01(Mathf.Min(bx, by) + 0.5f);
                    if (ba > 0f) c = Color.Lerp(c, new Color(dark.r, dark.g, dark.b, 1f), ba);
                }
                px[y * W + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        gloomSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 1f), 100f);   // 支点は上のはしの真ん中
        return gloomSprite;
    }
}
