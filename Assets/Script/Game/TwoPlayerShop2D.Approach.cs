using UnityEngine;

// 妨害が近づいてくる影(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「近づいてくる影」)
// 子ども(kidTimes)・おばあさん(grannyTimes)が出てくる approachShadowTime 秒前から、袋の画面のはし(来る側)に、
// その人の形の黒い影が少しずつ大きく・濃く、画面の中へのぞいてくる。出てくる時刻になったら影は消えて、本人が出てくる。
//  - 子ども: 1P・2P の両方の画面の右のはし(2人の袋に入れに来るので)
//  - おばあさん: 来る人の画面だけ(1P は左・2P は右のはし)。来る人は影を出し始めるときに決めて、その人の所に本当に来る(grannyPlanned)
//  - 影の濃さ・色 approachShadowColor、どこまで画面の中へのぞくか approachShadowPeek(その人の横幅の割合)
public partial class TwoPlayerShop2D
{
    readonly SpriteRenderer[] approachKid = new SpriteRenderer[2];   // 0 = 1P の画面・1 = 2P の画面
    SpriteRenderer approachGranny;
    readonly System.Collections.Generic.Dictionary<int, Player> grannyPlanned = new System.Collections.Generic.Dictionary<int, Player>();   // おばあさんが来る人(grannyTimes の番号ごと)

    // LateUpdate から毎フレーム(UpdateKid・UpdateGranny より前)
    void UpdateApproachShadows()
    {
        float T = Mathf.Max(0.5f, approachShadowTime);
        bool can = approachShadow && !shooterOn && !InEntry && timeLeft >= 0f && !IsTimeUp && !liftStarted && p1 != null && p2 != null;

        // 子ども
        float kidK = -1f;
        if (can && kidEnabled && kidTimes != null && !kidRunning)
            for (int i = 0; i < kidTimes.Length; i++)
                if (!kidDone.Contains(i) && timeLeft > kidTimes[i] && timeLeft <= kidTimes[i] + T)
                    kidK = Mathf.Max(kidK, 1f - (timeLeft - kidTimes[i]) / T);
        ShowKidShadow(0, p1, kidK);
        ShowKidShadow(1, p2, kidK);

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
        ShowGrannyShadow(target, grannyK);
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
