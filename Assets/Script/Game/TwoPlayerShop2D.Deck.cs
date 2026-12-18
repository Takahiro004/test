using System.Collections.Generic;
using UnityEngine;

// ランダム補充の山札(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs の「機能のON/OFF」→ Random Refill)
// トランプと同じ考え方:
//  - 山札 = 商品の一覧の商品1枚ずつ(一覧が50品なら50枚)
//  - 最初に、棚のマスの数だけ山札からランダムに引いて並べる(棚に6個なら、山札は残り44枚)
//  - 商品を取ったら、その商品のカードは山札に戻る。少し待って(Refill Delay)、空いたマスに山札からランダムに1枚引いて置く
//  - 棚が流れて画面の外で左へ回ったときも、その棚の商品を山札に戻して、引き直す
//  - 山札が空のときは、そのマスは空いたまま(次に回ってきたときに引く)
//  - この試合の献立の食材(Menu Ingredient Times が 1 以上のとき。初め 2):
//    1つの食材につき、試合のあいだにちょうど Menu Ingredient Times 回、間をあけて棚に出す(ふつうの引き方では引かない)。
//    試合の始めに、出す時刻(試合の進み具合)を決めておく(MakeMenuSchedule):
//    1回目は序盤(Menu Ingredient From 〜 First To)に、全部の食材を同じくらいの間かくで(少しずらして)。
//    2回目からは First To 〜 To の間の、ばらばらの時刻(同じ食材の前の回より後)。時刻が来たら、次に引くときに必ずその食材を引く。
//    To は、高額ラッシュ(HighRankZoneStart)が始まる Menu Ingredient Rush Margin だけ前までにする(ラッシュ中には出さない)。
//    数えるのは棚に置いたとき(MarkShown)。置いた商品は取られなくても数える(棚が流れて消えても出し直さない)
//  - Menu Ingredient Times が 0 なら前のやり方: まだ一度も棚に出ていない食材があれば、menuIngredientBoost の確率でその食材を引く。
//    残り時間が少なくなったら(まだの数 x 棚のスライドの間隔 より少ない)、必ずその食材を引く
//  - ランクごとの出やすさ(rankWeighting): ランクが高い商品ほど出にくく、試合の終盤に出始める。
//    ランク r の商品は、試合が rankStartProgress[r-1](0 = 始めから・1 = 終わり)まで進むまで引かない。
//    引ける商品の中から、重みで引く(重み 2 は重み 1 の2倍出やすい)。重みは試合の始め rankWeights[r-1] から、
//    終わり rankWeightsEnd[r-1] へ、試合の進み具合に合わせて変わる(終盤ほど高いランクが出やすくなる)
public partial class TwoPlayerShop2D
{
    readonly List<int> deck = new List<int>();   // 山札(商品の一覧の番号)
    readonly HashSet<int> shownCards = new HashSet<int>();   // この試合で一度でも棚に置いたカード

    // ランダム補充を使うか(商品の一覧が空なら使わない)
    bool UseDeck => randomRefill && productList != null && productList.Length > 0;

    void InitDeck()
    {
        deck.Clear();
        shownCards.Clear();
        menuSchedule.Clear();
        menuShownCount.Clear();
        menuScheduleFor = null;
        if (productList == null) return;
        for (int i = 0; i < productList.Length; i++) deck.Add(i);
    }

    // 山札からランダムに1枚引く(空なら -1)。献立の食材は、出す時刻が来ていればそちらを先に引く(Menu Ingredient Times)
    int DrawCard()
    {
        if (deck.Count == 0) return -1;
        int menuCard = menuIngredientTimes > 0 ? DrawScheduledMenuCard() : DrawPendingMenuCard();
        if (menuCard >= 0) return menuCard;
        int k = rankWeighting ? DrawIndexByRank() : DrawIndexPlain();
        if (k < 0) return -1;   // 今出せるランクのカードが残っていない(その場所は空ける)
        int card = deck[k];
        deck.RemoveAt(k);
        return card;
    }

    // 試合がどのくらい進んだか(0: 始め 〜 1: 終わり)。数え始める前(最初に棚を並べるとき)は 0
    float GameProgress => timeLeft < 0f || matchTime <= 0f ? 0f : Mathf.Clamp01(1f - timeLeft / matchTime);

    // ランクごとの出やすさで、山札の何枚目を引くか決める。今引けるランクのカードが無ければ -1(引かない)。
    // (前はふつうにランダムに引いていたので、棚にたくさん並べると、まだ出ないはずの高額商品が試合の始めから出た)
    int DrawIndexByRank()
    {
        float progress = GameProgress;
        float sum = 0f;
        var weights = new float[deck.Count];
        for (int i = 0; i < deck.Count; i++)
        {
            int r = Mathf.Clamp(productList[deck[i]] != null ? productList[deck[i]].rank : 1, 1, 5) - 1;
            float start = rankStartProgress != null && r < rankStartProgress.Length ? rankStartProgress[r] : 0f;
            float w0 = rankWeights != null && r < rankWeights.Length ? Mathf.Max(0f, rankWeights[r]) : 1f;
            float w1 = rankWeightsEnd != null && r < rankWeightsEnd.Length ? Mathf.Max(0f, rankWeightsEnd[r]) : w0;
            float w = Mathf.Lerp(w0, w1, progress);   // 試合の始め → 終わりで、出やすさが変わる
            weights[i] = progress >= start && !IsScheduledMenuCard(deck[i]) ? w : 0f;   // 献立の食材は決めた時刻にだけ出す
            sum += weights[i];
        }
        if (sum <= 0f) return -1;
        float pick = Random.value * sum;
        for (int i = 0; i < deck.Count; i++)
        {
            pick -= weights[i];
            if (pick < 0f && weights[i] > 0f) return i;
        }
        for (int i = deck.Count - 1; i >= 0; i--) if (weights[i] > 0f) return i;   // 計算の誤差で最後まで来たとき
        return -1;
    }

    // ランクを使わないとき: 献立の食材(決めた時刻にだけ出す)以外から、ふつうにランダムに引く。無ければ -1
    int DrawIndexPlain()
    {
        var ok = new List<int>();
        for (int i = 0; i < deck.Count; i++) if (!IsScheduledMenuCard(deck[i])) ok.Add(i);
        return ok.Count == 0 ? -1 : ok[Random.Range(0, ok.Count)];
    }

    // ---------- 献立の食材を、決めた回数・決めた時刻に出す(Menu Ingredient Times) ----------
    readonly Dictionary<string, List<float>> menuSchedule = new Dictionary<string, List<float>>();   // 食材 → 出す時刻(試合の進み具合)の一覧
    readonly Dictionary<string, int> menuShownCount = new Dictionary<string, int>();                 // 食材 → 棚に置いた回数
    MenuRecipe menuScheduleFor;   // どの献立で時刻を決めたか

    // このカードは、決めた時刻にだけ出す献立の食材か
    bool IsScheduledMenuCard(int card)
    {
        if (menuIngredientTimes <= 0 || !menuMission || currentMenu == null || currentMenu.ingredients == null) return false;
        var info = card >= 0 && card < productList.Length ? productList[card] : null;
        return info != null && System.Array.IndexOf(currentMenu.ingredients, info.name) >= 0;
    }

    // 出す時刻を決める: 1回目は序盤(From 〜 First To)に同じくらいの間かくで、2回目からは First To 〜 To のばらばらの時刻
    void MakeMenuSchedule()
    {
        menuSchedule.Clear();
        menuShownCount.Clear();
        menuScheduleFor = currentMenu;
        if (currentMenu == null || currentMenu.ingredients == null) return;
        var ings = new List<string>();
        foreach (var ing in currentMenu.ingredients) if (!string.IsNullOrEmpty(ing) && !ings.Contains(ing)) ings.Add(ing);
        int times = Mathf.Max(1, menuIngredientTimes);
        // 高額ラッシュ(高額商品が並び始める所)より前に、全部出し終える(ラッシュ中にそろえても、時間も袋の場所も足りないため)
        float rushAt = HighRankZoneStart();   // 残り秒数(無ければ -1。.Timer.cs)
        float rushProgress = rushAt > 0f && matchTime > 0f ? Mathf.Clamp01(1f - rushAt / matchTime) : 1f;
        float end = Mathf.Min(Mathf.Clamp01(menuIngredientTo), rushProgress - Mathf.Max(0f, menuIngredientRushMargin));
        float from = Mathf.Clamp(menuIngredientFrom, 0f, Mathf.Max(0f, end));
        float to = Mathf.Max(from, end);
        float firstTo = Mathf.Clamp(menuIngredientFirstTo, from, to);
        // 1回目: 序盤に、順番はばらばらで、同じくらいの間かく(少しずらす)
        var order = new List<string>(ings);
        for (int i = order.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }
        float step = (firstTo - from) / Mathf.Max(1, order.Count);
        for (int n = 0; n < order.Count; n++)
            menuSchedule[order[n]] = new List<float> { from + step * (n + 0.5f) + Random.Range(-0.3f, 0.3f) * step };
        // 2回目から: First To 〜 To の間の、ばらばらの時刻(同じ食材の前の回より少し後)
        foreach (var ing in ings)
        {
            var list = menuSchedule[ing];
            for (int round = 1; round < times; round++)
            {
                float lo = Mathf.Max(firstTo, list[list.Count - 1] + 0.1f);
                list.Add(lo < to ? Random.Range(lo, to) : to);
            }
        }
        foreach (var ing in ings) menuShownCount[ing] = 0;
        var sb = new System.Text.StringBuilder("[Shop2D] 献立の食材を出す時刻(試合の進み具合):");
        foreach (var kv in menuSchedule) sb.Append($" {kv.Key}=" + string.Join("/", kv.Value.ConvertAll(x => x.ToString("0.00"))));
        Debug.Log(sb.ToString());
    }

    // 時刻が来ている献立の食材があれば、そのカードを引く(いちばん早い時刻のもの)。無ければ -1
    int DrawScheduledMenuCard()
    {
        if (!menuMission || currentMenu == null || productList == null) return -1;
        if (menuScheduleFor != currentMenu) MakeMenuSchedule();
        if (timeLeft < 0f) return -1;   // 試合が始まる前(最初に棚を並べるとき)は出さない
        float progress = GameProgress;
        string best = null;
        float bestTime = float.MaxValue;
        foreach (var kv in menuSchedule)
        {
            int shown = menuShownCount.TryGetValue(kv.Key, out var c) ? c : 0;
            if (shown >= kv.Value.Count) continue;          // もう決めた回数出した
            float t = kv.Value[shown];
            if (t > progress || t >= bestTime) continue;    // まだ時刻が来ていない
            if (FindDeckCard(kv.Key) < 0) continue;         // 山札に無い(今棚に出ている)
            best = kv.Key;
            bestTime = t;
        }
        if (best == null) return -1;
        int card = FindDeckCard(best);
        deck.Remove(card);
        return card;
    }

    // 山札の中の、その名前のカード(無ければ -1)
    int FindDeckCard(string name)
    {
        foreach (int card in deck)
            if (productList[card] != null && productList[card].name == name) return card;
        return -1;
    }

    // 棚に置いたカードを覚える(PlaceProduct から)
    void MarkShown(int card)
    {
        if (card < 0) return;
        shownCards.Add(card);
        // 献立の食材を棚に置いた回数を数える(Menu Ingredient Times)
        var info = productList != null && card < productList.Length ? productList[card] : null;
        if (info != null && menuShownCount.TryGetValue(info.name, out var c)) menuShownCount[info.name] = c + 1;
    }

    // まだ一度も棚に出ていない献立の食材のカードを引く(引かないときは -1)
    int DrawPendingMenuCard()
    {
        var menu = currentMenu;
        if (!menuMission || menu == null || menu.ingredients == null || productList == null) return -1;

        int pendingCount = 0;                      // まだ出ていない食材の数
        var candidates = new List<int>();          // そのうち、今山札にあるカード
        foreach (var ing in menu.ingredients)
        {
            bool shown = false;
            var inDeck = new List<int>();
            for (int i = 0; i < productList.Length; i++)
            {
                if (productList[i] == null || productList[i].name != ing) continue;
                if (shownCards.Contains(i)) shown = true;
                if (deck.Contains(i)) inDeck.Add(i);
            }
            if (shown) continue;
            pendingCount++;
            candidates.AddRange(inDeck);
        }
        if (candidates.Count == 0) return -1;

        // 残り時間が少なければ必ず、そうでなければ menuIngredientBoost の確率で引く
        bool urgent = timeLeft >= 0f && timeLeft < (pendingCount + 1) * Mathf.Max(1f, shelfSlideInterval);
        if (!urgent && Random.value >= Mathf.Clamp01(menuIngredientBoost)) return -1;

        int card = candidates[Random.Range(0, candidates.Count)];
        deck.Remove(card);
        return card;
    }

    // カードを山札に戻す
    void ReturnCard(int card)
    {
        if (card >= 0) deck.Add(card);
    }
}
