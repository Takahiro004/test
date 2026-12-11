using UnityEngine;

// キックランプ(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「キック」→ Kick Lamp)
// キックのゲージが満タンになったら(蹴れるようになったら)、自分の画面の左上に、目立つランプを出す:
//  - ぽんと大きく出る(少し大きくなってから戻る)・後ろで光の線がゆっくり回る・ずっと明るく光る(kickLampBlink ON なら点滅)・まわりがぼんやり光る
//  - ランプの中に「KICK!」(kickLampText)、下に「Xでキック」(kickLampHint)
//  - 光った瞬間に音(スクリプトで作る「ピロリン」。kickLampSound)
//  - 蹴ってゲージが 0 に戻ったら・ゲージを出したら消える。タイムアップでも消える(TwoPlayerShop2D.Result.cs)
//  - 絵は全部スクリプトで描く(GetKickLampSprite・GetKickLampRaysSprite)。光の絵は高額商品のオーラと同じ GetAuraSprite
public partial class TwoPlayerShop2D
{
    static Sprite kickLampSprite, kickLampRaysSprite;
    static AudioClip kickLampClip;
    AudioSource kickLampAudio;

    // UpdateKickIcon(TwoPlayerShop2D.Kick.cs)から毎フレーム。on = 出す / topLeft = 画面の左上(カメラが上がった分も)
    // sx = 角から内側へ向かう向き(1P は 1 = 右へ / 画面の右上に出す 2P は -1 = 左へ)。spot = チュートリアルで暗くしている間(暗い幕より手前に描く)
    void UpdateKickLamp(Player p, bool on, Vector3 topLeft, float sx = 1f, bool spot = false)
    {
        if (!kickLamp || !on)
        {
            if (p.kickLampRoot != null) p.kickLampRoot.gameObject.SetActive(false);
            p.kickLampTime = -1f;
            return;
        }
        if (p.kickLampRoot == null) BuildKickLamp(p);
        if (p.kickLampTime < 0f)
        {
            p.kickLampTime = 0f;   // 今光った
            PlayKickLampSound();
        }
        p.kickLampRoot.gameObject.SetActive(true);
        if (p.kickLampRoot.gameObject.layer != p.layer) SetLayer(p.kickLampRoot.gameObject, p.layer);
        float t = p.kickLampTime;
        p.kickLampTime += Time.deltaTime;

        float d = Mathf.Max(0.3f, kickLampSize);
        p.kickLampRoot.position = topLeft + new Vector3(sx * (d * 0.6f + kickLampOffset.x), -d * 0.6f + kickLampOffset.y, 0f);
        int up = spot ? 600 : 0;   // 暗い幕(3400)より手前へ
        p.kickLampGlow.sortingOrder = 2940 + up; p.kickLampRays.sortingOrder = 2941 + up; p.kickLampBody.sortingOrder = 2942 + up;
        p.kickLampText.GetComponent<MeshRenderer>().sortingOrder = 2943 + up; p.kickLampHint.GetComponent<MeshRenderer>().sortingOrder = 2943 + up;
        // ぽんと出る: 0 → 1.3 倍(0.15秒) → 1 倍(0.25秒)。そのあとは小さく脈打つ
        float pop = t < 0.15f ? Mathf.Lerp(0f, 1.3f, t / 0.15f)
                  : t < 0.4f ? Mathf.Lerp(1.3f, 1f, (t - 0.15f) / 0.25f)
                  : 1f + 0.04f * Mathf.Sin(t * 8f);
        p.kickLampRoot.localScale = Vector3.one * (d * pop);

        Color c = kickLampColor;
        bool blink = !kickLampBlink || Mathf.Repeat(t * 3f, 1f) < 0.6f;       // 点滅(kickLampBlink が ON のときだけ。初めは OFF = ずっと明るい)
        float flash = t < 0.4f ? 1f : (blink ? 1f : 0.55f);
        p.kickLampBody.color = new Color(Mathf.Lerp(c.r * 0.5f, c.r, flash), Mathf.Lerp(c.g * 0.5f, c.g, flash), Mathf.Lerp(c.b * 0.5f, c.b, flash), 1f);
        p.kickLampGlow.color = new Color(c.r, c.g, c.b, (blink ? 0.75f : 0.35f) * (t < 0.4f ? 1.2f : 1f));
        p.kickLampRays.transform.localRotation = Quaternion.Euler(0f, 0f, -t * 40f);   // 光の線がゆっくり回る
        p.kickLampRays.color = new Color(1f, Mathf.Lerp(1f, c.g, 0.3f), Mathf.Lerp(1f, c.b, 0.3f), blink ? 0.7f : 0.4f);
        p.kickLampText.color = blink ? Color.white : new Color(1f, 1f, 1f, 0.75f);
        p.kickLampHint.color = new Color(1f, 0.95f, 0.3f, 1f);
    }

    void BuildKickLamp(Player p)
    {
        var root = new GameObject($"KickLamp_{p.name}").transform;
        root.gameObject.layer = p.layer;
        p.kickLampRoot = root;
        SpriteRenderer Part(string n, Sprite sp, float size, int order)
        {
            var sr = new GameObject(n).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root, false);
            sr.gameObject.layer = p.layer;
            sr.sprite = sp;
            sr.sortingOrder = order;
            Vector2 ss = sp.bounds.size;
            sr.transform.localScale = new Vector3(size / ss.x, size / ss.y, 1f);   // 親の大きさ 1 = ランプの直径
            return sr;
        }
        p.kickLampGlow = Part("Glow", GetAuraSprite(0), 2.0f, 2940);
        p.kickLampRays = Part("Rays", GetKickLampRaysSprite(), 2.2f, 2941);
        p.kickLampBody = Part("Lamp", GetKickLampSprite(), 1f, 2942);
        p.kickLampText = MakeText("LampText", root, p.layer, kickLampText, Color.white, 2943);
        p.kickLampText.fontStyle = FontStyle.Bold;
        SetTextSize(p.kickLampText, FitSize(kickLampText, 0.8f, 0.35f, 0.06f));
        p.kickLampText.transform.localPosition = new Vector3(0f, 0.02f, -0.01f);
        p.kickLampHint = MakeText("LampHint", root, p.layer, kickLampHint, Color.white, 2943);
        p.kickLampHint.fontStyle = FontStyle.Bold;
        SetTextSize(p.kickLampHint, FitSize(kickLampHint, 1.6f, 0.3f, 0.035f));
        p.kickLampHint.transform.localPosition = new Vector3(0f, -0.72f, -0.01f);
    }

    void PlayKickLampSound()
    {
        if (!kickLampSound || kickLampVolume <= 0f) return;
        if (kickLampAudio == null) { kickLampAudio = gameObject.AddComponent<AudioSource>(); kickLampAudio.playOnAwake = false; }
        if (kickLampClip == null)
        {
            // 「ピロリン」: 高い音を3つ、少しずつ上げながら鳴らす
            int rate = 44100, n = (int)(rate * 0.45f);
            var data = new float[n];
            float[] notes = { 1046.5f, 1318.5f, 1568f };
            for (int i = 0; i < n; i++)
            {
                float time = i / (float)rate;
                int k = Mathf.Min(2, (int)(time / 0.11f));
                float local = time - k * 0.11f;
                float env = Mathf.Exp(-local * (k == 2 ? 6f : 18f));
                data[i] = Mathf.Sin(2f * Mathf.PI * notes[k] * time) * env * 0.5f + Mathf.Sin(4f * Mathf.PI * notes[k] * time) * env * 0.15f;
            }
            kickLampClip = AudioClip.Create("KickLamp", n, 1, rate, false);
            kickLampClip.SetData(data, 0);
        }
        kickLampAudio.PlayOneShot(kickLampClip, kickLampVolume);
    }

    // ランプ: 丸い玉(真ん中が白っぽく、ふちへ色が濃くなる)・上の左にツヤ・ふちに暗い輪。白で描いて色をかける
    static Sprite GetKickLampSprite()
    {
        if (kickLampSprite != null) return kickLampSprite;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        float r = n / 2f - 1f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x - n / 2f + 0.5f, dy = y - n / 2f + 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                if (d > 1f) { px[y * n + x] = Color.clear; continue; }
                float edge = Mathf.Clamp01((1f - d) * r);                       // ふちのなめらかさ
                float shade = d > 0.9f ? 0.35f : Mathf.Lerp(1f, 0.75f, d);         // ふちは暗い輪
                // ツヤ(左上)
                float hx = dx / r + 0.35f, hy = dy / r - 0.4f;
                float hl = Mathf.Clamp01(1f - Mathf.Sqrt(hx * hx * 2.2f + hy * hy * 6f) * 2.2f);
                float v = Mathf.Clamp01(shade + hl * 0.8f);
                px[y * n + x] = new Color(v, v, v, edge);
            }
        tex.SetPixels(px);
        tex.Apply();
        kickLampSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return kickLampSprite;
    }

    // 光の線: 真ん中から外へ、12本の三角の光(外へいくほど薄い)
    static Sprite GetKickLampRaysSprite()
    {
        if (kickLampRaysSprite != null) return kickLampRaysSprite;
        const int n = 160;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        const int rays = 12;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x - n / 2f + 0.5f, dy = y - n / 2f + 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f);
                float ang = Mathf.Atan2(dy, dx) / (2f * Mathf.PI) * rays;
                float w = Mathf.Abs(Mathf.Repeat(ang, 1f) - 0.5f) * 2f;          // 0 = 線の真ん中 → 1 = 線のあいだ
                float a = d > 1f || d < 0.35f ? 0f : Mathf.Clamp01((0.35f - w) * 6f) * (1f - d);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        kickLampRaysSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return kickLampRaysSprite;
    }
}
