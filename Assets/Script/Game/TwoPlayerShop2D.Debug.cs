using UnityEngine;

// デバッグモード(TwoPlayerShop2D の続き。設定の欄は TwoPlayerShop2D.cs のいちばん上「デバッグモード」)
// debugMode を ON にして再生すると、試したいことだけをじっくり確かめられるように、次のようにする(再生を止めると元に戻る。シーンの値は変えない):
//  - 棚はスライドしない(shelfSlide を OFF)
//  - 商品は乱雑に置かず、まっすぐ立てて並べる(shelfMessy を OFF)
//  - 棚に並ぶ商品を debugProducts の名前の商品だけにする(空なら全部。名前は表(CSV)・商品の一覧と同じ)。
//    ランクごとの出やすさ(rankWeighting)は使わない(時間が進まないので、高いランクがいつまでも出ないため)
//  - 制限時間なし(時間が減らない。タイマーの表示も出さない)
//  - お邪魔なし(子ども kidEnabled・おばあさん grannyEnabled を OFF)
//  - キックのチュートリアル(段ボールイベント boxEventEnabled)なし。キックは初めから使える
// Start(TwoPlayerShop2D.cs)から、商品の表(CSV)を読んだあと・棚に並べる前に呼ぶ
public partial class TwoPlayerShop2D
{
    bool DebugNoTimeLimit => debugMode;

    void ApplyDebugMode()
    {
        if (!debugMode) return;
        shelfSlide = false;
        shelfMessy = false;
        kidEnabled = false;
        grannyEnabled = false;
        boxEventEnabled = false;
        showGameTimer = false;
        rankWeighting = false;

        // 出したい商品だけにする
        if (debugProducts != null && debugProducts.Length > 0 && productList != null)
        {
            var want = new System.Collections.Generic.HashSet<string>();
            foreach (var n in debugProducts) if (!string.IsNullOrWhiteSpace(n)) want.Add(n.Trim());
            var list = new System.Collections.Generic.List<ProductInfo>();
            var found = new System.Collections.Generic.HashSet<string>();
            foreach (var info in productList)
                if (info != null && want.Contains(info.name)) { list.Add(info); found.Add(info.name); }
            foreach (var n in want)
                if (!found.Contains(n)) Debug.LogWarning($"[Shop2D] デバッグモード: 商品「{n}」が商品の一覧にありません(名前を確かめてください)");
            if (list.Count > 0) productList = list.ToArray();
            else if (want.Count > 0) Debug.LogWarning("[Shop2D] デバッグモード: Debug Products の商品が1つも見つからないので、全部の商品を出します");
        }
        Debug.Log($"[Shop2D] デバッグモード: 棚のスライドなし・まっすぐ並べる・制限時間なし・お邪魔なし・段ボールイベントなし・商品 {productList?.Length ?? 0} 種類");
    }
}
