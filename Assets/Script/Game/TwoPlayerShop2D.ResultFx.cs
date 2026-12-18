using System.Collections;
using UnityEngine;

// 勝ち負けが決まったときの演出(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「タイムアップ」→ Result Confetti / Result Gloom)
//  - 勝った人の画面: 画面の下から、紙吹雪が上へ飛び出す(resultConfettiBursts 回。resultConfettiInterval 秒おき)。ひらひら回りながら落ちてくる
//    勝ちの文字は、こい橙のふちを付けて、大きく出てぽよんとおさまる(WordPopRoutine)
//  - 負けた人の画面: マンガの「ガーン」(resultGloom)。画面の上のはしから、細い黒いたて線(先がとがる)が画面の横いっぱいに、ザーッと下へ伸びる
//    (本数 resultGloomLineCount・長さ resultGloomMaxLength。ところどころ太くて長い線)。上のはしは暗いかげ(resultGloomShade)。
//    画面の色は明るい灰色(resultGloomStartColor)から暗い灰色(resultGloomEndColor)へだんだん暗くなる。
//    線がおりたら、負けの文字(こい紺色に白いふち)が上から重たく落ちてきて、着いたら画面ごとズンと沈む
//    (2026-12-18: 初めは「雨」(Result Lose Fx = Rain。TwoPlayerShop2D.ResultRain.cs)。この「ガーン」は Result Lose Fx = Gloom のとき)
//  - 引き分けのときは、どちらも出さない
//  - 範囲は画面に実際に映っている所いっぱい(PlayerVisibleRect。PlayerViewSize より広いことがある)
//  - 勝ち負けの文字は 3003(ふちは 3002)。演出は文字より奥・画面の色(3000)より手前(3001)。絵はスクリプトで描く
public partial class TwoPlayerShop2D
{
    static Sprite gloomLineSprite;

    // ShowResultOnPlayerScreen から。root は勝ち負けの表示の入れ物(シーンを読み込み直すと一緒に消える)
    void StartResultFx(Player p, int result, Transform root)
    {
        var word = root.Find("Result") != null ? root.Find("Result").GetComponent<TextMesh>() : null;
        if (result > 0)
        {
            if (word != null) { AddWordOutline(word, new Color(0.62f, 0.3f, 0.02f)); StartCoroutine(WordPopRoutine(word)); }   // こい橙のふち・ぽんと大きく出る
            if (resultConfetti) StartCoroutine(ConfettiRoutine(p, root));
        }
        if (result < 0 && resultGloom)
        {
            if (resultLoseFx == ResultLoseFx.Rain) StartCoroutine(RainRoutine(p, root, word));   // 雨(TwoPlayerShop2D.ResultRain.cs)
            else StartCoroutine(GloomRoutine(p, root, word));
        }
    }

    // その人の画面に実際に映っている範囲(カメラのズームと画面の形から。PlayerViewSize より広いことがある)
    Rect PlayerVisibleRect(Player p)
    {
        Vector2 view = PlayerViewSize();
        Vector2 c = new Vector2(0f, CameraFollowY);
        float w = view.x, h = view.y;
        if (switcher != null && p != null && p.screen >= 0 && p.screen < switcher.screens.Length)
        {
            var cam = switcher.screens[p.screen].camera;
            if (cam != null && cam.orthographic)
            {
                h = cam.orthographicSize * 2f;
                w = h * cam.aspect;
                if ((view.x < view.y) != (w < h)) { float t = w; w = h; h = t; }   // 画面を回しているときは縦横が入れ替わる
                c = new Vector2(p.hasCameraBase ? p.cameraBase.x : cam.transform.position.x, cam.transform.position.y);
            }
        }
        return new Rect(c.x - w / 2f, c.y - h / 2f, w, h);
    }

    // 文字のふち(8方向に同じ文字をずらして重ねる。子にするので、文字を動かす・大きくすると一緒に動く)
    void AddWordOutline(TextMesh word, Color color)
    {
        float th = word.characterSize * word.fontSize / 64f * 6.4f * 0.035f;   // 1行の高さの 3.5%
        int order = word.GetComponent<MeshRenderer>().sortingOrder - 1;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            var o = MakeText("Outline", word.transform, word.gameObject.layer, word.text, color, order);
            o.font = word.font;
            o.fontSize = word.fontSize;
            o.characterSize = word.characterSize;
            o.fontStyle = word.fontStyle;
            o.anchor = word.anchor;
            o.alignment = word.alignment;
            o.lineSpacing = word.lineSpacing;
            o.GetComponent<MeshRenderer>().material = word.GetComponent<MeshRenderer>().material;
            o.transform.localPosition = new Vector3(Mathf.Cos(a) * th, Mathf.Sin(a) * th, 0.01f);
            o.transform.localRotation = Quaternion.identity;
            o.transform.localScale = Vector3.one;
        }
    }

    // 勝ち: 文字が大きく出て、ぽよんと元の大きさにおさまる
    IEnumerator WordPopRoutine(TextMesh word)
    {
        for (float time = 0f; time < 0.6f; time += Time.deltaTime)
        {
            if (word == null) yield break;
            float t = time / 0.6f;
            float k = 1f + 0.6f * Mathf.Exp(-6f * t) * Mathf.Cos(t * Mathf.PI * 3f);   // 1.6倍 → ゆれながら 1倍
            word.transform.localScale = Vector3.one * Mathf.Max(0.01f, k * Mathf.Clamp01(t * 8f));
            yield return null;
        }
        if (word != null) word.transform.localScale = Vector3.one;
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
        Rect vis = PlayerVisibleRect(p);   // 画面に実際に映っている範囲いっぱいに飛ばす
        Vector2 view = vis.size;
        float bottom = vis.yMin, top = vis.yMax;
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
        float rainAcc = 0f;   // 降らせる紙吹雪の、まだ出していない枚数(小数)
        for (float time = 0f; burstDone < bursts || pieces.Count > 0 || resultConfettiKeep; time += Time.deltaTime)
        {
            if (root == null) yield break;
            // 飛び出させたあとは、結果の画面のあいだずっと、上から紙吹雪をひらひら降らせ続ける(Result Confetti Keep)
            if (resultConfettiKeep && time >= 1.2f)
            {
                rainAcc += Mathf.Max(0f, resultConfettiRainRate) * Time.deltaTime;
                while (rainAcc >= 1f)
                {
                    rainAcc -= 1f;
                    float w = view.x * 0.024f * Random.Range(0.8f, 1.3f);
                    pieces.Add(new ConfettiPiece
                    {
                        tr = MakeBagPart("Confetti", root, p.layer, colors[Random.Range(0, colors.Length)], 3001, false),
                        pos = new Vector2(vis.center.x + Random.Range(-view.x * 0.5f, view.x * 0.5f), top + view.y * 0.03f),
                        vel = new Vector2(Random.Range(-view.x * 0.05f, view.x * 0.05f), -fallMax * Random.Range(0.6f, 1f)),
                        w = w, h = w * Random.Range(0.45f, 0.7f),
                        angle = Random.Range(0f, 360f), spin = Random.Range(-360f, 360f),
                        flip = Random.Range(0f, 6.3f), flipSpeed = Random.Range(6f, 14f), sway = Random.Range(0f, 6.3f),
                    });
                }
            }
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
                        pos = new Vector2(vis.center.x + Random.Range(-view.x * 0.48f, view.x * 0.48f), bottom - view.y * 0.03f),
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
    class GloomLine
    {
        public SpriteRenderer sr;
        public float x, w, len, delay;
    }

    // 画面の上のはしから、細い黒いたて線が画面の横いっぱいに、ザーッと下へ伸びる。上のはしは暗いかげ。
    // 線がおりたら、「あなたの負け！」が上からズーンと落ちてきて、画面ごとズンと沈む。画面の色はだんだん暗い灰色へ
    IEnumerator GloomRoutine(Player p, Transform root, TextMesh word)
    {
        Rect vis = PlayerVisibleRect(p);
        float topY = vis.yMax;
        var panel = root.Find("Panel") != null ? root.Find("Panel").GetComponent<SpriteRenderer>() : null;
        Vector3 rootBase = root.position;

        // 負けの文字: こい紺色に白いふち(明るい灰色の上でも、黒い線の上でも読めるように)。線がおりてから落ちてくる
        Vector3 wordBase = Vector3.zero;
        float wordTop = float.NaN;   // 負けの文字の上のはし(線をここまでにする)
        if (word != null)
        {
            // 文字の高さは計算で出す(作ったばかりの文字は、まだ形(bounds)ができていないことがあるため)。真ん中そろえなので、上のはし = 真ん中 + 高さの半分
            int rows = word.text.Split('\n').Length;
            float h = word.characterSize * word.fontSize / 64f * 6.4f * 1.15f * rows;   // FitSize と同じ見積もり
            wordTop = word.transform.position.y + h / 2f;
            word.color = new Color(0.1f, 0.12f, 0.28f);
            AddWordOutline(word, Color.white);
            wordBase = word.transform.position;
            word.gameObject.SetActive(false);
        }

        // 上のはしの暗いかげ(上ほど暗い)
        var shade = new GameObject("GloomShade").AddComponent<SpriteRenderer>();
        shade.transform.SetParent(root, false);
        shade.gameObject.layer = p.layer;
        shade.sprite = GetGloomShadeSprite();
        shade.sortingOrder = 3001;
        Vector2 shs = shade.sprite.bounds.size;
        shade.transform.localScale = new Vector3(vis.width * 1.1f / shs.x, vis.height * 0.3f / shs.y, 1f);
        shade.transform.position = new Vector3(vis.center.x, topY, -0.2f);   // 線(-0.3)より奥
        shade.color = new Color(0f, 0f, 0f, 0f);

        // たて線: 画面の横いっぱいに、すき間なくばらばらに並べる。ところどころ太くて長い線をまぜる
        var lines = new System.Collections.Generic.List<GloomLine>();
        int n = Mathf.Max(1, resultGloomLineCount);
        float maxLen = vis.height * Mathf.Clamp(resultGloomMaxLength, 0.05f, 1f);
        // いちばん長い線(じわじわ伸びたあとも)を、負けの文字の上のはしまでにする(Result Gloom Stop At Word)
        if (resultGloomStopAtWord && !float.IsNaN(wordTop))
            maxLen = Mathf.Clamp(topY - wordTop + vis.height * resultGloomWordOverlap, vis.height * 0.05f, maxLen);
        float lenLimit = maxLen;
        maxLen /= 1.2f;   // じわじわ 1.2 倍まで伸びるので、その分短くしておく
        Sprite sprite = GetGloomLineSprite();
        Vector2 ss = sprite.bounds.size;
        float slot = vis.width * 1.02f / n;
        for (int i = 0; i < n; i++)
        {
            var sr = new GameObject("GloomLine").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root, false);
            sr.gameObject.layer = p.layer;
            sr.sprite = sprite;
            sr.sortingOrder = 3001;
            sr.color = resultGloomLineColor;
            sr.enabled = false;
            bool accent = Random.value < 0.15f;   // 太くて長い線
            lines.Add(new GloomLine
            {
                sr = sr,
                x = vis.xMin - vis.width * 0.01f + slot * (i + Random.Range(0.1f, 0.9f)),
                w = vis.width * (accent ? Random.Range(0.016f, 0.024f) : Random.Range(0.005f, 0.013f)),
                len = maxLen * (accent ? Random.Range(0.8f, 1f) : Mathf.Lerp(0.25f, 0.85f, Random.value * Random.value + 0.2f * Random.value)),
                delay = Random.Range(0f, 0.3f),
            });
        }

        const float growTime = 0.22f;
        const float wordAt = 0.45f;      // 文字が落ち始める時刻
        const float wordFall = 0.28f;    // 文字が落ちてくる時間
        bool landed = false;
        for (float time = 0f; ; time += Time.deltaTime)
        {
            if (root == null) yield break;
            // 画面の色: 明るい灰色 → だんだん暗い灰色
            if (panel != null)
                panel.color = Color.Lerp(resultGloomStartColor, resultGloomEndColor, Mathf.SmoothStep(0f, 1f, time / Mathf.Max(0.1f, resultGloomDarkTime)));
            shade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(resultGloomShade) * Mathf.Clamp01(time / 0.5f));

            // たて線: ザーッと伸びて、そのあともじわじわ伸びる
            foreach (var l in lines)
            {
                float t = time - l.delay;
                float k = t <= 0f ? 0f : t < growTime ? 1f - (1f - t / growTime) * (1f - t / growTime) : 1f + Mathf.Min(0.2f, (t - growTime) * 0.05f);
                l.sr.enabled = k > 0f;
                l.sr.transform.localScale = new Vector3(l.w / ss.x, Mathf.Clamp(l.len * k, 0.0001f, lenLimit) / ss.y, 1f);
                l.sr.transform.position = new Vector3(l.x, topY + (root.position.y - rootBase.y), -0.3f);   // 絵の支点は上のはし
            }

            // 負けの文字: 上から重たく落ちてきて、少しはねて止まる。着いた瞬間に画面ごとズンと沈む
            if (word != null && time >= wordAt)
            {
                word.gameObject.SetActive(true);
                float t = (time - wordAt) / wordFall;
                float y;
                if (t < 1f) y = Mathf.Lerp(vis.height * 0.7f, 0f, t * t);                             // 落ちる(だんだん速く)
                else y = vis.height * 0.025f * Mathf.Exp(-7f * (t - 1f) * wordFall) * Mathf.Abs(Mathf.Sin((t - 1f) * wordFall * 18f));   // 小さくはねる
                float squash = t >= 1f ? 1f - 0.1f * Mathf.Exp(-10f * (t - 1f) * wordFall) : 1f;   // 着いたとき少しつぶれる
                word.transform.position = wordBase + new Vector3(0f, y, 0f) + (root.position - rootBase);   // ズンで画面と一緒に沈む
                word.transform.localScale = new Vector3(2f - squash, squash, 1f);
                if (t >= 1f) landed = true;
            }
            // ズン: 文字が着いたら、画面ごと少し沈んで戻る
            if (landed)
            {
                float t2 = time - (wordAt + wordFall);
                float dip = vis.height * 0.03f * Mathf.Exp(-8f * t2) * Mathf.Cos(t2 * 25f);
                root.position = rootBase - new Vector3(0f, dip, 0f);
            }
            yield return null;
        }
    }

    // 上のはしの暗いかげの絵(白。上が濃く、下へ消える。支点は上のはしの真ん中)。色をかけて使う
    static Sprite gloomShadeSprite;
    static Sprite GetGloomShadeSprite()
    {
        if (gloomShadeSprite != null) return gloomShadeSprite;
        const int W = 4, H = 64;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
        {
            float v = (y + 0.5f) / H;   // 0 = 下 → 1 = 上
            for (int x = 0; x < W; x++) px[y * W + x] = new Color(1f, 1f, 1f, v * v);
        }
        tex.SetPixels(px);
        tex.Apply();
        gloomShadeSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 1f), 100f);
        return gloomShadeSprite;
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
