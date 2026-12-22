using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 2人プレイ用: 商品棚(画面2)で1P/2Pがカーソルで商品を掴むと、
/// 商品とカーソルがそのプレイヤーの画面(1P=画面1 / 2P=画面3)へ移る。
/// 自分の画面では横にだけ動ける(高さは dropHeight で固定)。
/// Aボタンを押すと商品を離し、Rigidbody2Dで自由落下する。
/// 離した後、カーソルは商品棚へ戻る。
/// 1P/2Pの画面にはレジ袋があり、商品が入った瞬間にその商品の金額が出て、袋の合計に足される。
/// 袋の外に落ちた商品(床に着いた / 袋の外で止まった)は消える。
/// 1人が商品を掴んでから grabWindow 秒以内に、もう1人が同じ商品を掴むと「掴み合い」になり、
/// 棚の画面にゲージが出る。ゲージが最大に近いときにAで止めた方が商品を勝ち取る(チャージインパクト風)。
/// 2人ともAを押すまで掴み合いは終わらない。引き分け(表示の数字が同じ)ならやり直す。
/// コントローラーは「最初にAボタンを押した方が1P、次が2P」で割り当てる。
/// キーボードは予備(1P: WASD+Space / 2P: 矢印+Enter)。
/// 棚の商品は取られると、少し待ってから同じ場所に同じ商品が補充される。
/// DisplayTestSwitcher と併用する。
///
/// 棚の画面(画面2)は 横 / 縦 / 縦(モニターだけ回す) を shopOrientation で切り替えられる。
/// ファイルの分け方(すべて同じ1つのスクリプト。partial class):
///   TwoPlayerShop2D.cs        設定の欄・初期化・棚・移動・掴む/離す・画面表示
///   TwoPlayerShop2D.Clash.cs  掴み合い
///   TwoPlayerShop2D.Bag.cs    レジ袋・金額・袋の外の商品を消す
///   TwoPlayerShop2D.Sprites.cs 商品の図形(四角・丸・三角・多角形・L字など)・矢印・ゲージの形の自動生成
///   TwoPlayerShop2D.Entry.cs  エントリー画面(A で参加 → 2人そろったらカウントダウン → 開始)
///   TwoPlayerShop2D.Pads.cs   コントローラーの 1P/2P の登録(F2。パソコンに保存して、次からも同じ側にする)
///   TwoPlayerShop2D.Input.cs  コントローラー/キーボードの入力
///   TwoPlayerShop2D.ShopView.cs 棚の画面の向き(横/縦)・カメラ
///   TwoPlayerShop2D.Shelf.cs  棚(段と列・商品を置く場所・仮の棚/画像/3Dモデルの見た目)
///   TwoPlayerShop2D.Fragile.cs 割れる商品(上に重さが乗ると割れて袋から消える)
///   TwoPlayerShop2D.Creak.cs  袋がきしむ擬音(重くなってきたら袋のまわりに「ミシ…」)
///   TwoPlayerShop2D.Menu.cs   献立ミッション(食材5品がそろったら、それ以降の商品が1.2倍)
///   TwoPlayerShop2D.Deck.cs   ランダム補充の山札(引く・戻す)
///   TwoPlayerShop2D.Frame.cs  操作中の画面の枠(商品を持って自分の画面を操作しているとき、プレイヤーの色の枠)
///   TwoPlayerShop2D.Csv.cs    商品のステータスを表(CSV)から読み込む
///   TwoPlayerShop2D.Products.cs 商品の一覧(ProductInfo。名前・ランク・金額・画像・3Dモデル)・3Dモデルの商品・値札
///   TwoPlayerShop2D.PlayerView.cs 1P/2Pの画面の大きさ(どんな形の画面でも範囲が全部映る)・床/袋の配置
///   TwoPlayerShop2D.Monitor.cs 縦型モニター用 / 横型モニター用の配置の切り替え
///   TwoPlayerShop2D.Screens.cs 1P/棚/2P をどのカメラ(ディスプレイ)に映すかの割り当て・入れ替え
///   TwoPlayerShop2D.Result.cs タイムアップのあとの勝ち負けの表示・もう一度
///   TwoPlayerShop2D.CursorModel.cs カーソルを3Dモデル(手など)にする
///   TwoPlayerShop2D.Weight.cs 商品の重さ(仮の重さ)・最後に持ち上げたとき重すぎたら袋が破れる(0円)
///   TwoPlayerShop2D.Lift.cs   タイムアップのあと、結果発表の前にレジ袋を持ち上げる(こぼれた商品は合計から引く)
///   TwoPlayerShop2D.Kick.cs   キック(LBでゲージ → Aで威力 → 足が飛んで相手のレジ袋が揺れる)
///   TwoPlayerShop2D.Timer.cs  制限時間(棚の画面に残り時間を出す)
///   Inspector の欄の順番が変わらないように、public の設定はすべて本体に置く
/// </summary>
public partial class TwoPlayerShop2D : MonoBehaviour
{
    [Header("デバッグモード(試したいことだけを確かめる。TwoPlayerShop2D.Debug.cs)")]
    [Tooltip("ON にして再生すると: 棚がスライドしない・商品をまっすぐ立てて並べる・棚に Debug Products の商品だけ並ぶ・制限時間なし・お邪魔(子ども・おばあさん)なし・段ボールイベントなし・エントリー画面(カウントダウン・献立の紙の演出)なし。再生する前に ON にする")]
    public bool debugMode = false;
    [Tooltip("デバッグモードで棚に並べる商品の名前(表(CSV)と同じ名前。1つの欄に1つ)。空なら全部の商品")]
    public string[] debugProducts = new string[0];
    public enum DebugMenuItems { Off, CurrentMenu, AllMenus }
    [Tooltip("デバッグモードで、棚を献立の食材だけにする。Off: しない(Debug Products のとおり) / Current Menu: この試合の献立の食材だけ(献立をそろえる演出を試す用。献立は Menu Fixed Index で決められる) / All Menus: 献立表(Menus)の全部の献立の食材。Debug Products に名前があれば、それも足す")]
    public DebugMenuItems debugMenuItems = DebugMenuItems.Off;
    [Tooltip("デバッグモードで、1つの段に並べる商品の数(並んだら次の段へ)。棚の商品はマウスでドラッグ＆ドロップして、好きな段に置ける")]
    public int debugPerRow = 4;

    [Header("動きの重さ")]
    [Tooltip("1秒に描く回数の上限(60 なら 1秒に 60 回まで)。上限が無いと PC が全力で描き続けて、熱や電気の使いすぎで電源が落ちることがある。0 なら上限なし")]
    public int targetFrameRate = 60;

    [Header("参照・文字(フォント)。文字は再生する前に決める")]
    public DisplayTestSwitcher switcher;
    [Tooltip("ゲーム中の文字のフォント(.ttf / .otf を Assets に入れて、ここへドラッグ)。日本語が入っているフォントにする。空なら Unity の標準フォント")]
    public Font textFont;
    [Tooltip("文字の解像度(1〜4)。大きいほどくっきりする(見た目の大きさは変わらない)。2 で前の2倍")]
    [Range(1, 4)] public int textResolution = 2;
    [Tooltip("文字の右下に影(ずらした文字)を重ねる。二重に見えて読みにくいので初めは OFF。再生する前に決める")]
    public bool textShadow = false;   // 2026-11-18 プログラマー: 文字を二重に重ねない

    [Header("モニターの置き方と画面の配置(机・袋の位置と大きさは Portrait Layout の中)")]
    [Tooltip("縦型モニター: 本番 / 横型(縦と同じ見た目): 横のモニターの真ん中に本番と同じ縦長の画面を出す / 横型(横いっぱい): 横のモニターに合わせて並べ直す。再生中に変えてもすぐ反映(商品・カーソルの大きさは新しく出たものから)")]
    public MonitorMode monitorMode = MonitorMode.Portrait;
    [Tooltip("縦型モニターのとき、棚の画面を90度回して描くか(Windows は横のまま棚のモニターだけ倒したとき用。逆さならもう一方)。1P/2P は「1P/2Pの画面」の P1/P2 Screen Rotation")]
    public ScreenRotation shopScreenRotation = ScreenRotation.None;
    [Tooltip("縦の配置(縦型モニター・横型(縦と同じ見た目)で使う)")]
    public LayoutProfile portraitLayout = LayoutProfile.PortraitDefault();
    [Tooltip("横の配置(横型(横いっぱい)で使う)")]
    public LayoutProfile landscapeLayout = LayoutProfile.LandscapeDefault();
    [Tooltip("縦の画面の横:縦の比率(9:16 なら 0.5625)。横型(縦と同じ見た目)のときは、この形を横のモニターの真ん中に出す")]
    public float playerViewAspect = 9f / 16f;
    [Tooltip("机(床)と見えない壁を、画面の外まで何倍に広げるか(2で画面に見えている机の2倍。左右に半分ずつはみ出す)。商品は画面の外へ飛び出せる。カーソルと袋は画面の中のまま")]
    [Range(1f, 4f)] public float deskExtend = 2f;
    [Tooltip("縦型モニターのとき、1Pの画面(ディスプレイ1)を90度回して描く。Windows は横のまま、モニターだけ縦に置いたとき用(逆さに見えたらもう一方)。横型のときは回さない")]
    public ScreenRotation p1ScreenRotation = ScreenRotation.None;
    [Tooltip("縦型モニターのとき、2Pの画面(ディスプレイ3)を90度回して描く。Windows は横のまま、モニターだけ縦に置いたとき用(逆さに見えたらもう一方)。横型のときは回さない")]
    public ScreenRotation p2ScreenRotation = ScreenRotation.None;
    // 下の8つは「モニターの置き方」で選んだ配置(portraitLayout / landscapeLayout)から毎フレーム入る
    [HideInInspector] public float playerViewWidth = 10f;
    [HideInInspector] [Range(0f, 0.5f)] public float floorFromBottom = 0.04f;
    [HideInInspector] [Range(0.2f, 1f)] public float deskWidthRatio = 1f;
    [HideInInspector] public float deskThickness = 0.5f;
    [HideInInspector] [Range(0f, 1.2f)] public float dropHeightRatio = 0.85f;
    [HideInInspector] [Range(0.1f, 1f)] public float bagWidthRatio = 0.8f;
    [HideInInspector] [Range(0.05f, 1f)] public float bagHeightRatio = 0.65f;
    [HideInInspector] [Range(-0.5f, 0.5f)] public float bagXRatio = 0f;
    // 下の6つは、上の割合から自動で計算する(Inspector には出さない)
    [HideInInspector] public float dropHeight = 3.5f;
    [HideInInspector] public float textScale = 2f;   // 「モニターの置き方」の配置から入る
    [HideInInspector] public float cursorScale = 1.2f;
    [HideInInspector] public float productSize = 1.4f;
    [HideInInspector] public float floorY = -4.5f;   // 自動で計算(floorFromBottom)
    [HideInInspector] public float wallX = 8.9f;     // 自動で計算(画面に見えている机の端。カーソル・袋はこの中)
    [HideInInspector] public float bagX = 0f;        // 自動で計算(bagXRatio)
    [HideInInspector] public float bagWidth = 5f;    // 自動で計算(bagWidthRatio)
    [HideInInspector] public float bagHeight = 4f;   // 自動で計算(bagHeightRatio)

    [Header("画面の割り当て(0始まり。DisplayTestSwitcher の Screens の番号)・背景の色")]
    [Tooltip("1Pの画面を、Screens の何番のカメラに映すか(0, 1, 2)。再生中に入れ替えてもすぐ反映。3つは別々の番号にする")]
    public int screenP1 = 0;     // 初期: ディスプレイ1 = 1P
    [Tooltip("棚の画面を、Screens の何番のカメラに映すか。棚をメインディスプレイに出すなら、そのカメラの番号にする")]
    public int screenShop = 1;   // 初期: ディスプレイ2 = 商品棚
    [Tooltip("2Pの画面を、Screens の何番のカメラに映すか")]
    public int screenP2 = 2;     // 初期: ディスプレイ3 = 2P
    [Tooltip("背景の色は、画面の番号ではなく役割について回る(入れ替えても 1P は赤のまま)")]
    public Color p1BackColor = new Color(0.45f, 0.12f, 0.12f);
    public Color shopBackColor = new Color(0.12f, 0.40f, 0.15f);
    public Color p2BackColor = new Color(0.12f, 0.20f, 0.50f);
    public bool arrangeCameras = true;

    [Header("表示用レイヤー番号(名前の登録は不要)")]
    public int layerP1 = 8;
    public int layerShop = 9;
    public int layerP2 = 10;

    [Header("機能のON/OFF: 操作・画面(チェックを外すとその機能が止まる)")]
    [Tooltip("自分の画面: 商品を持っている間は横にだけ動く。OFFなら上下にも動ける")]
    public bool horizontalOnlyOnOwnScreen = true;
    [Tooltip("自分の画面: 商品を持っている間、RB で時計回り・LB で反時計回りに回せる(キーボード予備: 1P E・R / 2P 右Ctrl・右Alt)")]
    public bool rotateHeldProduct = true;
    [Tooltip("ON: RB を押しているあいだ少しずつ回る(Rotate Hold Speed) / OFF: 前のように押すたびに90度ずつ")]
    public bool rotateHoldContinuous = true;
    [Tooltip("RB を押しているあいだ回る速さ(度/秒。時計回り)")]
    public float rotateHoldSpeed = 120f;
    [Tooltip("自分の画面: 商品を持っている間、商品のまわりに回転の目印(時計回りの矢印の輪)を出す(RB で回せることが分かるように)。見た目は「回転の目印」")]
    public bool showRotateHint = true;
    [Tooltip("1P/2Pの画面: どんな形の画面でも範囲が全部映るように、カメラを自動でズームする")]
    public bool autoFitPlayerScreens = true;
    [Tooltip("1P/2Pの画面: 商品を持って自分の画面(レジ袋の画面)を操作しているあいだ、その画面のふちにプレイヤーの色の枠を出す")]
    public bool showOwnScreenFrame = true;
    [Tooltip("棚の画面: 棚を操作しているプレイヤーの色の枠を出す。1人なら全部その人の色、2人なら縦に半分ずつ(どちらが左かは Shop Frame Left Is P1)")]
    public bool showShopScreenFrame = true;
    [Tooltip("エントリー画面: 再生したらまずエントリー画面を出し、1P/2P が A で参加したらカウントダウンして開始(制限時間は開始から数える)。OFF ならすぐ始まる")]
    public bool showEntryScreen = true;
    [Tooltip("コントローラー: F2(またはビューボタン長押し)で登録した 1P用・2P用のコントローラーを、いつも同じ側にする(登録はパソコンに保存される)。OFF なら、最初に A を押した方が 1P")]
    public bool fixedPadAssignment = true;
    [Tooltip("キーボードも予備として使える(1P: WASD+Space+Q / 2P: 矢印+Enter+右Shift)")]
    public bool useKeyboard = true;
    [Tooltip("画面の左上に、今起きたこと・コントローラーの状態を出す(確認用)")]
    public bool showOverlayLabel = true;
    [Tooltip("Esc キーでゲームを終わらせる(ビルドしたゲームだけ。エディターでは止まらない)。コントローラー登録の途中の Esc は、登録をやめるほう")]
    public bool quitOnEscape = true;
    [HideInInspector] public bool fillPlayerScreen = true;

    [Header("機能のON/OFF: 棚")]
    [Tooltip("棚の画面: 仮の棚(背板・柱・段の板)を出して、商品を板の上に乗せる。OFFなら今までどおり商品だけが浮いて並ぶ。棚の画像・3Dモデルは「棚の見た目」に入れる")]
    public bool showShelf = true;
    [Tooltip("棚: 取られた商品を同じ場所に補充する")]
    public bool refillShelf = true;
    [Tooltip("棚: ランダム補充。商品の一覧を山札にして、棚にはランダムに引いて置く。取った商品は山札に戻り、空いたマスには山札からランダムに補充。OFF なら、取った場所に同じ商品を補充")]
    public bool randomRefill = true;
    [Tooltip("棚: ランダム補充で、ランクが高い商品ほど出にくく、試合の終盤に出始める(出やすさ Rank Weights・出始める時期 Rank Start Progress)。OFF なら全部同じ出やすさ")]
    public bool rankWeighting = true;
    [Tooltip("棚: 高いランクの商品が出始める少し前に、棚の画面のタイマーの下に予告の文字を右から左へ流す(欄は「高額商品の予告」)")]
    public bool highRankNotice = true;
    [Tooltip("ランクの高い商品(Aura From Rank 以上)のまわりに、ゆらゆら動くモヤモヤの光(オーラ)を出す(欄は「高額商品のオーラ」)")]
    public bool highRankAura = true;
    [Tooltip("棚の画面: 棚は横に長くつながっていて、Shelf Slide Interval 秒ごとに左から次の棚がスライドしてくる。OFF なら棚は1つだけで動かない")]
    public bool shelfSlide = true;
    [Tooltip("棚の画面: 棚の商品の上に値札(名前と金額。黒いふち。商品より手前)を出す。再生中に変えてもすぐ反映")]
    public bool showPriceTags = true;
    [Tooltip("値札の文字の大きさ(1 で前の大きさ)")]
    public float priceTagSize = 1.4f;
    [Tooltip("ON: 値札は、プレイヤーの手(棚の画面のカーソル)をかざした商品にだけ出す / OFF: 全部の商品にいつも出す。再生中に変えてもすぐ反映")]
    public bool priceTagOnHover = true;
    [Tooltip("ON: 値札に商品名も出す(名前と金額の2行) / OFF: 金額だけ。再生中に変えてもすぐ反映")]
    public bool priceTagWithName = true;   // 2026-11-27 プログラマー: 名前も出す
    [Tooltip("値札と商品のあいだのすき間(値札は商品のすぐ上に出る)")]
    public float priceTagGap = 0.05f;
    [Tooltip("値札の文字の色(好きな色に変えてよい。再生中に変えてもすぐ反映)")]
    public Color priceTagFontColor = Color.white;
    [Tooltip("値札の文字のふち(枠線)の色(好きな色に変えてよい。再生中に変えてもすぐ反映)")]
    public Color priceTagBorderColor = Color.black;
    [Tooltip("値札の文字のふちの太さ(文字の高さに対する割合。0 でふちなし)")]
    [Range(0f, 0.2f)] public float priceTagBorderWidth = 0.07f;   // 2026-11-27 プログラマー: 黒いふち・文字の色は調整する
    [Tooltip("棚の画面: 横のとき、配置が全部映るようにカメラを自動でズームする")]
    public bool autoFitShopScreen = true;
    [Tooltip("棚の画面: 縦のとき、上の空き場所に「TIMER」の目印を出す")]
    public bool showTimerPlaceholder = true;

    [Header("機能のON/OFF: 袋・商品")]
    [Tooltip("★自分の画面: 床と左右の壁を作る")]
    public bool createFloor = true;
    [Tooltip("★自分の画面: レジ袋を置く(合計金額も袋といっしょに出る)")]
    public bool createBag = true;
    [Tooltip("レジ袋: 袋の上に合計金額を出す")]
    public bool showBagTotal = true;
    [Tooltip("レジ袋: 商品が入ったときに、商品名と「+¥金額」を出す(商品名は金額の上)")]
    public bool showPricePopup = true;
    [Tooltip("レジ袋: 袋の外に落ちた商品を消す(袋に入らなかったもの・袋から場外に落ちたもの)")]
    public bool removeOutsideBag = true;
    [Tooltip("レジ袋: 袋から場外に落ちて消えた商品の金額を、合計から引く")]
    public bool subtractSpilledFromTotal = true;
    [Tooltip("ON: 消すのは机(床)に落ちた商品だけ(袋のふちや、ほかの商品の上で止まった商品は消さない) / OFF: 袋の外で Remove After Stop Time 秒止まった商品も消す")]
    public bool removeOnlyOnDesk = true;
    [Tooltip("ON: 袋の絵の幅の中にある商品は、当たり判定の袋からはみ出して机に触れていても消さない(袋の絵の外の机に落ちたら消す) / OFF: 当たり判定の袋の外で机に触れたら消す")]
    public bool removeKeepInBagLook = true;
    [Tooltip("ON: 袋の幅の範囲(袋の絵の幅。上へずっと伸びる)に入って止まったら金額を足し、範囲から出たら引く(袋の口より上に積んだ商品も数える) / OFF: 前のように、当たり判定の袋の口より下に入ったら足す")]
    public bool bagZoneCount = true;
    [Tooltip("袋の幅の範囲で、これだけの秒数止まったら入ったことにする(落ちている途中は数えない)")]
    public float bagZoneRestTime = 0.3f;
    [Tooltip("範囲から出たことにする、範囲の外側へのゆとり(ゲームの長さ。ふちでガタガタ出入りしないように)")]
    public float bagZoneMargin = 0.15f;
    [Tooltip("レジ袋: 割れる商品(一覧の Fragile。たまご など)の上に重さが乗ると、割れて袋から消え、金額を合計から引く")]
    public bool breakFragile = true;
    [Tooltip("商品の重さ: 仮の重さを使う(名前から決めた適当な値。飲み物・魚・肉は重く、お菓子は軽い)。OFF なら商品の一覧の Weight を使う")]
    public bool useTempWeights = true;
    [Tooltip("献立ミッション: 献立の食材5品が全部自分の袋に入ったら「○○完成！」。それ以降に袋に入れた商品の金額が Menu Bonus Rate 倍")]
    public bool menuMission = true;

    [Header("機能のON/OFF: 掴み合い・キック")]
    [Tooltip("掴み合い: 2人が同じ商品を続けて掴んだら掴み合いになる")]
    public bool clashEnabled = true;
    [Tooltip("掴み合い: 引き分けならやり直す。OFFならランダムで勝ちを決める")]
    public bool clashRematchOnTie = true;
    [Tooltip("掴み合い: 始まった瞬間、棚の画面の真ん中に大きな帯と文字(Clash Intro Text)を出し、Clash Intro Time 秒たってから連打(ゲージ)を始める")]
    public bool clashIntro = true;
    [Tooltip("始まりの表示の文字")]
    public string clashIntroText = "掴み合い発生‼";
    [Tooltip("始まりの表示を出す秒数(この間の A は連打に数えない)")]
    public float clashIntroTime = 1.2f;
    [Tooltip("始まりの表示の帯の高さ(棚の画面の高さの割合)")]
    public float clashIntroBandHeight = 0.22f;
    [Tooltip("始まりの表示の帯の色")]
    public Color clashIntroBandColor = new Color(0.75f, 0.05f, 0.1f, 0.95f);
    [Tooltip("掴み合い: 始まりの表示(掴み合い発生‼)が消えたあと、ゲージを出す前に、同じ形・同じ色の帯で遊び方(Clash Hint Format)を出す")]
    public bool clashHint = true;
    [Tooltip("遊び方の帯の文字。{0} は連打の回数(Clash Mash Count)に置きかわる")]
    public string clashHintFormat = "Aボタンを相手より早く{0}回連打‼";
    [Tooltip("遊び方の帯を出す秒数(この間の A は連打に数えない)")]
    public float clashHintTime = 1.5f;
    [Tooltip("掴み合い: 掴み合いの間(勝ち負けを出している間も)は、制限時間を止める")]
    public bool clashPauseTimer = true;
    [Tooltip("掴み合い: 掴み合いの間は、2人の手(カーソル)を出さない(棚の画面・自分の画面とも)")]
    public bool clashHideHands = true;
    [Tooltip("掴み合い: 掴み合いの間は、2人の袋の画面を暗くする(キックのチュートリアルと同じように)。終わったら元に戻る")]
    public bool clashDarkPlayers = true;
    [Tooltip("掴み合いの間の袋の画面の暗さ(0 = 暗くしない・1 = 真っ黒)")]
    public float clashDarkAmount = 0.7f;
    [Tooltip("掴み合い: ゲージを、画面を大きく使う斜めの形にする(左下から1P・右上から2Pが真ん中のVSへ伸びる)。OFFなら横に2本の形")]
    public bool clashGaugeDiagonal = true;
    [Tooltip("掴み合い: 横に2本の形のとき、ゲージを棚の画面の真ん中に出す(連打式でもタイミング式でも効く)")]
    public bool clashGaugeCentered = true;
    [Tooltip("掴み合い: 決着したら、勝った人の画面の真ん中に「勝ち」、負けた人の画面の真ん中に「負け」を大きく出す(秒数は Clash Win Lose Time)")]
    public bool showClashWinLose = true;
    [Tooltip("キック: 棚を操作中(商品を持っていないとき)にXでキックできる")]
    public bool kickEnabled = true;
    [Tooltip("キック: 袋に商品を入れてためる。Kick Charge Items 個で満タンになったら蹴れる(左上の足のマークがゲージ)。蹴ったら 0 に戻る。OFF なら今までどおり Kick Cooldown 秒ごとに蹴れる")]
    public bool kickCharge = true;
    [Tooltip("キック: 足が届いたら相手のレジ袋を揺らす")]
    public bool kickShakeBag = true;
    [Tooltip("キック: 足が届いたら1P/2Pの画面を揺らす")]
    public bool kickShakeScreen = true;
    [Tooltip("キック: 蹴った人のレジ袋・画面も揺れる(強さは Kick Self Shake)")]
    public bool kickShakeSelf = true;

    [Header("機能のON/OFF: 制限時間・タイムアップ")]
    [Tooltip("棚の画面: 残りのプレイ時間(制限時間)を出す。縦のときは上の空き場所、横のときは画面の上")]
    public bool showGameTimer = true;
    [Tooltip("ON: 残り時間を横長のゲージで出す(右端から始まって左へ減る。減っていく端にアイコンが付いて進む) / OFF: 前の数字だけ")]
    public bool timerGauge = true;
    [Tooltip("ゲージの上に乗るアイコン。空なら Assets/Resources/TimerCart.png(買い物カート)")]
    public Sprite timerGaugeIcon;
    [Tooltip("ゲージの横幅(棚の画面の横幅の割合)")]
    public float timerGaugeWidth = 0.86f;
    [Tooltip("ON: タイムアップしたら、棚の画面のゲージを消す(「タイムアップ！」や結果の文字と重なるため)")]
    public bool timerHideGaugeOnTimeUp = true;
    [Tooltip("ゲージの太さ(上の空き場所の高さの割合)")]
    public float timerGaugeBarHeight = 0.06f;
    [Tooltip("丸(つまみ)の大きさ(直径。上の空き場所の高さの割合)。アイコンはこの丸の中に入る")]
    public float timerKnobDiameter = 0.3f;
    [Tooltip("ゲージの残りの部分と丸の色(黄色にそろえる)")]
    public Color timerBarMainColor = new Color(1f, 0.78f, 0.05f, 1f);
    [Tooltip("ON: ゲージの高額ラッシュ(高額商品が並び始める「?」のマークの所から左はし=終わりまで)を、初めから Timer Bar Rush Color(少し明るい黄色)で塗って区切り、加速の矢印を重ねる。丸がそこに入ったら丸もその色に")]
    public bool timerHighRankColor = true;
    [Tooltip("ゲージの高額ラッシュの色(いつもの黄色を少し明るく。丸がそこに入ったら丸もこの色)")]
    public Color timerBarRushColor = new Color(1f, 0.92f, 0.45f, 1f);
    [Tooltip("ON: 高額ラッシュの所に、加速の矢印(<<<。丸が進む左向き)を重ねて、左へ流す")]
    public bool timerRushArrows = true;
    [Tooltip("加速の矢印の色の付け方。Single(初め): 1色(Timer Rush Arrow Color。濃いオレンジ) / Gradient: 下の2色(Left / Right Color)のグラデーション / Rainbow: 区間全体にかけたレインボー(右はし=ラッシュの始まり 赤 → 橙 → 黄 → 緑 → 青 → 左はし 紫。矢印は流れながら色が変わる)")]
    public TimerRushArrowColorMode timerRushArrowColorMode = TimerRushArrowColorMode.Single;
    public enum TimerRushArrowColorMode { Single, Gradient, Rainbow }
    [Tooltip("加速の矢印の色(Timer Rush Arrow Color Mode が Single のとき)")]
    public Color timerRushArrowColor = new Color(1f, 0.45f, 0.02f, 1f);
    [Tooltip("レインボーの色の濃さ(0 = 白 〜 1 = こい)")]
    public float timerRushRainbowSaturation = 0.85f;
    [Tooltip("Timer Rush Arrow Color Mode が Gradient のとき: 区間の左はし(終わり)の矢印の色。右はしの色までグラデーション")]
    public Color timerRushArrowLeftColor = new Color(0.9f, 0.08f, 0.15f, 1f);
    [Tooltip("Timer Rush Arrow Color Mode が Gradient のとき: 区間の右はし(ラッシュの始まり)の矢印の色")]
    public Color timerRushArrowRightColor = new Color(1f, 0.62f, 0.05f, 1f);
    [Tooltip("加速の矢印の高さ(ゲージの太さの何倍か。1 より大きいとゲージから少しはみ出す)")]
    public float timerRushArrowSize = 1.8f;
    [Tooltip("加速の矢印が流れる速さ(1秒に矢印いくつ分)")]
    public float timerRushArrowSpeed = 1.5f;
    [Tooltip("ゲージの過ぎた部分(丸より右)の色")]
    public Color timerBarPassedColor = new Color(1f, 1f, 1f, 0.45f);
    [Tooltip("ON: ゲージの、お邪魔キャラ(子ども・おばあさん)・高額商品・段ボールイベントが起きる所の上に「?」のマークを出す(丸がそこに着いたら消える)")]
    public bool timerEventMarks = true;
    [Tooltip("「?」のマークの大きさ(直径。上の空き場所の高さの割合)")]
    public float timerEventMarkSize = 0.22f;
    [Tooltip("「?」のマークの色(丸の色。? は黒)")]
    public Color timerEventMarkColor = new Color(1f, 0.85f, 0.15f, 1f);
    [Tooltip("「?」のマークの真ん中から、ゲージの線までの高さ(マークの大きさの割合。0.75 でしっぽの先が線のすぐ上)")]
    public float timerEventMarkGap = 0.8f;
    [Tooltip("「?」のマークが、コインのようにくるくる回り始める時間(その出来事の何秒前から。0 で回らない)")]
    public float timerEventMarkSpinTime = 5f;
    [Tooltip("「?」のマークが回る速さ(1秒に何回転。出来事に近づくほど、これの 1.8 倍まで速くなる)")]
    public float timerEventMarkSpinSpeed = 1.2f;
    [Tooltip("出来事が始まる瞬間(丸が着いたとき)、マークが回るのを止めて、何倍に大きくなるか")]
    public float timerEventMarkPopScale = 1.25f;
    [Tooltip("大きくなったマークを見せておく秒数(そのあと、ふっと消える)")]
    public float timerEventMarkPopHold = 0.6f;
    [Tooltip("タイムアップ: 操作を止めて、棚の画面を左右2つに分けて勝ち負けを出す。Aボタンでもう一度。OFFなら「タイムアップ！」と出るだけで続けられる")]
    public bool showResultOnTimeUp = true;
    [Tooltip("タイムアップ: 勝ち負けの前に、棚の画面で合計金額の棒グラフ(1P 赤・2P 青)が下から伸びる結果発表を出す")]
    public bool showResultBars = true;
    [Tooltip("タイムアップ: 結果発表の前に「袋持ち上げターン」。1P/2P のレジ袋を持ち上げて数秒耐える。袋からこぼれて落ちた商品は消えて、その金額を合計から引く(詰め放題の「持ち上げてこぼれたら無し」)")]
    public bool bagLiftOnTimeUp = true;
    [Tooltip("タイムアップ: 最後に袋を持ち上げたとき、袋の中の商品の重さの合計が Bag Max Weight を超えていたら袋の底が破れて、中身が落ちて散らばり、その人の金額は0円になる(Bag Lift On Time Up が ON のとき)")]
    public bool bagTearEnabled = true;
    [Tooltip("レジ袋: 袋の中が重くなってきたら(破れる重さに近づいたら)、袋のまわりに「ミシ…」などの擬音を出す。重いほどたくさん出る")]
    public bool bagCreakEnabled = true;

    [Header("制限時間・エントリー・結果発表")]
    [Tooltip("1ゲームのプレイ時間(秒)。再生を始めたときから数える。180で3分")]
    public float matchTime = 180f;   // 2026-12-18: 3分にした。シーンに保存された前の値(2分)を使わないように、名前を gameTime から変えた
    [Tooltip("エントリー画面: 2人そろってから始まるまでのカウントダウンの秒数")]
    public float entryCountdown = 3f;
    [Tooltip("2人そろったら、カウントダウンの前に、棚の画面の真ん中に大きく献立の紙を出す秒数(0 で出さない)。献立ミッションが OFF のときは出さない")]
    public float menuRevealTime = 5f;
    [Tooltip("始まりに出す献立の紙の左上の、献立のマークの大きさ(紙の縦横の短いほうの割合)。献立名はマークにかからない幅に収める")]
    public float menuRevealBadgeSize = 0.28f;
    [Tooltip("エントリー画面: 棚の画面に出すゲーム名")]
    public string entryTitle = "詰め放題バトル";
    [Tooltip("残りがこの秒数以下になったら、時間の文字を赤くする")]
    public float timerWarningTime = 10f;
    [Tooltip("勝ち負けを出してから、Aボタンでもう一度遊べるようになるまでの秒数(連打でうっかり始まらないように)")]
    public float resultRestartDelay = 1.5f;
    [Tooltip("1P/2P の画面の「あなたの勝ち！」「あなたの負け！」の大きさ(画面の横幅の割合。縦は画面の高さの 0.36 まで)")]
    public float resultWordWidth = 0.9f;
    [Tooltip("ON: 勝った人の画面に、画面の下から紙吹雪を上へ飛び出させる")]
    public bool resultConfetti = true;
    [Tooltip("紙吹雪を1回に飛ばす枚数")]
    public int resultConfettiCount = 60;
    [Tooltip("紙吹雪を飛ばす回数")]
    public int resultConfettiBursts = 3;
    [Tooltip("紙吹雪を飛ばす間(秒)")]
    public float resultConfettiInterval = 0.9f;
    [Tooltip("ON: 紙吹雪を飛び出させたあとも、結果の画面のあいだずっと、上から紙吹雪を降らせ続ける")]
    public bool resultConfettiKeep = true;
    [Tooltip("ずっと降らせる紙吹雪の、1秒あたりの枚数")]
    public float resultConfettiRainRate = 25f;
    [Tooltip("ON: 負けた人の画面に、マンガの「ガーン」を出す(画面の上のはしから、細い黒いたて線がたくさん下へ伸びてきて、画面がだんだん暗い灰色になる)")]
    public bool resultGloom = true;
    public enum ResultLoseFx { Rain, Gloom }
    [Tooltip("負けた人の画面の演出。Rain: 暗い雲から雨がザーザー降って、下で水がはねる(残念な感じ) / Gloom: マンガの「ガーン」(上から黒いたて線)")]
    public ResultLoseFx resultLoseFx = ResultLoseFx.Rain;
    [Tooltip("(Rain のとき)1秒に降らせる雨つぶの数")]
    public float resultRainRate = 110f;
    [Tooltip("(Rain のとき)雨の色")]
    public Color resultRainColor = new Color(0.78f, 0.86f, 1f, 0.55f);
    [Tooltip("(Rain のとき)雨のかたむき(度。+ で右へ流れる)")]
    public float resultRainAngle = -12f;
    [Tooltip("ON: 雨つぶが画面の下のほう(地面)で止まって、水のはねを出す / OFF(初め): 地面は無く、画面の下のはしの外まで降る")]
    public bool resultRainSplash = false;
    [Tooltip("(Rain のとき)画面の色: 始め(少し暗い青っぽい灰色)")]
    public Color resultRainStartColor = new Color(0.55f, 0.6f, 0.68f, 0.95f);
    [Tooltip("(Rain のとき)画面の色: だんだんこの色(暗い青っぽい灰色)になる。かかる秒数は Result Gloom Dark Time")]
    public Color resultRainEndColor = new Color(0.2f, 0.23f, 0.3f, 0.96f);
    [Tooltip("「ガーン」のたて線の本数(画面の横いっぱいに並べる)")]
    public int resultGloomLineCount = 90;
    [Tooltip("「ガーン」のたて線の、いちばん長い線の長さ(画面の高さの割合)。線ごとにこれより短い長さになる")]
    public float resultGloomMaxLength = 0.62f;
    [Tooltip("ON: 「ガーン」のいちばん長い線を、負けの文字の上のはしまでにする(文字にかかるか、かからないかくらい。Result Gloom Max Length より短くなる)")]
    public bool resultGloomStopAtWord = true;
    [Tooltip("Result Gloom Stop At Word のとき、線が文字の上のはしにかかる長さ(画面の高さの割合。0 でちょうど上のはし・マイナスで手前で止まる)")]
    public float resultGloomWordOverlap = 0.02f;
    [Tooltip("「ガーン」の、画面の上のはしの暗いかげの濃さ(0〜1。上ほど暗く、下へ消えていく)")]
    [Range(0f, 1f)] public float resultGloomShade = 0.65f;
    [Tooltip("「ガーン」のたて線の色")]
    public Color resultGloomLineColor = new Color(0.05f, 0.05f, 0.07f, 1f);
    [Tooltip("負けた人の画面の色(はじめ)。ここから Result Gloom End Color へだんだん暗くなる")]
    public Color resultGloomStartColor = new Color(0.9f, 0.9f, 0.92f, 0.95f);
    [Tooltip("負けた人の画面の色(最後)")]
    public Color resultGloomEndColor = new Color(0.5f, 0.5f, 0.55f, 0.95f);
    [Tooltip("負けた人の画面が暗くなりきるまでの秒数")]
    public float resultGloomDarkTime = 3f;
    [Tooltip("結果発表: 伸び始める位置から画面の上の端までが表す金額(カメラが引く前)")]
    public int resultBarScreenAmount = 10000;
    [Tooltip("結果発表: 棒の先がこの高さ(伸び始める位置〜画面の上の端を1として)まで来たら、カメラが棒の先を追いかけて上へ進む。1なら上の端(レジ袋と金額は画面の外になる)。0.7くらいならレジ袋と金額も見える")]
    [Range(0.1f, 1f)] public float resultBarFollowHeight = 0.7f;
    [Tooltip("結果発表: カメラが引いたとき、棒の太さ(と2本の間隔)はここまでしか細くならない(引く前を1として。0.5なら半分まで)")]
    [Range(0.05f, 1f)] public float resultBarMinWidth = 0.6f;
    [Tooltip("結果発表: カメラが引いたとき、金額・レジ袋・名前・目盛りの文字はここまでしか小さくならない(引く前を1として)")]
    [Range(0.05f, 1f)] public float resultBarMinTextSize = 0.7f;
    [Tooltip("結果発表: 速さの基準。棒が下の端から上の端まで(Result Bar Screen Amount ぶん)伸びる秒数。実際の速さは、これに下の Start/End Speed を掛ける")]
    public float resultBarGrowTime = 2.5f;
    [Tooltip("結果発表: 伸び始めの速さ(Grow Time の速さを1として。0.2なら5分の1のゆっくり)")]
    public float resultBarStartSpeed = 0.2f;
    [Tooltip("結果発表: いちばん速くなったときの速さ(Grow Time の速さを1として)")]
    public float resultBarEndSpeed = 2.5f;
    [Tooltip("結果発表: 伸び始めの速さから、いちばん速い速さになるまでの秒数(最初はゆっくり、だんだん速くなる)")]
    public float resultBarAccelTime = 3f;
    [Tooltip("結果発表: 伸び終わってから、全体が見えるように縮める(カメラが引く)動きの秒数。大きいほどゆっくり")]
    public float resultBarOverviewTime = 2.5f;
    [Tooltip("結果発表: 全体を見せてから、勝ち負けの画面になるまでの秒数")]
    public float resultBarHoldTime = 1.5f;
    [Tooltip("結果発表: 背景の色(上が上の色、下が下の色で、なめらかにつなぐ)")]
    public Color resultBarBackTop = new Color(0.86f, 0.9f, 0.96f);
    public Color resultBarBackBottom = new Color(0.97f, 0.93f, 0.84f);
    [Tooltip("結果発表: 文字(金額・名前・見出し・目盛り)の大きさ。1で前の大きさ")]
    public float resultBarTextScale = 1.5f;

    [Header("カーソル・コントローラー")]
    public float cursorSpeed = 8f;
    public Color p1Color = new Color(1f, 0.3f, 0.3f);
    public Color p2Color = new Color(0.3f, 0.5f, 1f);
    [Tooltip("スティックの遊び(これ未満は無視)")]
    public float stickDeadzone = 0.2f;

    [Header("カーソル(画像か3Dモデル。どちらも未設定なら矢印を自動生成)")]
    public Sprite p1CursorSprite;
    public Sprite p2CursorSprite;
    [Tooltip("1Pのカーソルの3Dモデル(プレハブ。手のモデルなど)。入れると画像の代わりに出る。空なら画像")]
    public GameObject p1CursorModel;
    [Tooltip("2Pのカーソルの3Dモデル(プレハブ)。空で 1P に入っていたら、1P と同じモデルを使う")]
    public GameObject p2CursorModel;
    [Tooltip("カーソルの3Dモデルの向き(度)。手のひらや指先がこちらを向かないときに変える。再生前に決める")]
    public Vector3 cursorModelRotation;
    [Tooltip("カーソルの3Dモデルの大きさ(1で画像のカーソルと同じくらい)。再生前に決める")]
    public float cursorModelSize = 1f;
    [Tooltip("掴む点(カーソルの位置)からモデルをずらす量(カーソルの大きさを1として)。指先で掴むように見せたいときに合わせる。再生前に決める")]
    public Vector2 cursorModelOffset;
    [Tooltip("2Pのカーソルの3Dモデルを左右反転する(右手のモデルを2Pでは左手に見せる)")]
    public bool mirrorP2CursorModel = true;
    [Tooltip("棚の画面の手のそばに「1P」「2P」をプレイヤーの色で出す(どちらの手か分かるように)。再生前に決める")]
    public bool cursorShowPlayerLabel = false;   // 2026-11-18 プログラマー: 縁取りだけでいい(1P/2P の文字はいらない)。前の名前 cursorPlayerLabel の値がシーンに残っていたので名前を変えた
    [Tooltip("「1P」「2P」の位置(手の真ん中から。カーソルの大きさを1として。X=右・Y=上)。再生中に変えてもすぐ反映")]
    public Vector2 cursorLabelOffset = new Vector2(0.5f, -0.6f);
    [Tooltip("「1P」「2P」の文字の大きさ(1でふつう)。再生中に変えてもすぐ反映")]
    public float cursorLabelSize = 1f;
    [Tooltip("手の3Dモデル全体に、プレイヤーの色をどのくらい掛けるか(乗算。0 = 付けない 〜 1 = 色そのものを掛ける。0.3 くらいでうっすら)。再生中に変えてもすぐ反映")]
    [Range(0f, 1f)] public float cursorModelTintAmount = 0f;   // 2026-11-18 プログラマー: 手のモデルには色を付けない(縁取りだけ)。前の名前 cursorModelTint の値がシーンに残っていたので名前を変えた
    [Tooltip("手の3Dモデルの縁取りの太さ(手の大きさの割合。0.08 なら8%はみ出す。0 なら縁取りなし)。色は枠と同じプレイヤーの色。再生前に決める")]
    [Range(0f, 0.3f)] public float cursorOutlineWidth = 0.08f;
    [Tooltip("手のモデル専用のライトを使う(手だけを照らす。商品・棚は照らさない)")]
    public bool handLightEnabled = true;
    [Tooltip("ON: 手のライトは手のモデルだけを照らす(ライトレイヤー)。OFF: 商品・棚も含めて全部を照らす(手に光が届かないときに、原因を確かめる用)。再生中に変えてもすぐ反映")]
    public bool handLightOnlyHand = true;
    [Tooltip("手のライトの向き(度)。0,0,0 で正面(カメラの側)から。X プラスで上から・Y プラスで左から。再生中に変えてもすぐ反映")]
    public Vector3 handLightRotation = new Vector3(20f, -15f, 0f);
    [Tooltip("手のライトの明るさ。再生中に変えてもすぐ反映")]
    public float handLightIntensity = 1f;
    [Tooltip("手のライトの色")]
    public Color handLightColor = Color.white;
    [Tooltip("手のモデルの明るさ(1 でそのまま・1.5 で1.5倍)。ライトを使わず、手のマテリアルの色を直接明るくする(ライトが手に届かないとき用)。再生中に変えてもすぐ反映")]
    public float handModelBrightness = 1f;
    [Tooltip("手の3Dモデルの「つかむ」モーション(手のモデルの FBX の ▶ を開いた中のクリップ)。商品を掴んだときに再生して、最後のコマで止まる")]
    public AnimationClip cursorGrabClip;
    [Tooltip("手の3Dモデルの「はなす」モーション。商品を離したとき(掴み合いで取られたときも)に再生して、最後のコマで止まる")]
    public AnimationClip cursorReleaseClip;
    [Tooltip("手のモーションの速さ(1 でそのまま・2 で2倍速・3 で3倍速)。次に掴む・離すときから反映")]
    public float cursorMotionSpeed = 3f;
    [Tooltip("ON: 掴む・離すでモーションを再生する。OFF: 再生せずに、「つかむ」クリップの1コマで止めた形にする(掴んだら Cursor Grab Pose Time・離したら Cursor Release Pose Time のコマ)")]
    public bool cursorMotionAnimate = false;
    [Tooltip("Cursor Motion Animate が OFF のとき、掴んだ形にする「つかむ」クリップの位置(0 = 始め 〜 1 = 終わり)。次に掴むときから反映")]
    [Range(0f, 1f)] public float cursorGrabPoseTime = 1f;
    [Tooltip("Cursor Motion Animate が OFF のとき、離した形にする「つかむ」クリップの位置(0 = 始め 〜 1 = 終わり)。ゲームの最初もこの形")]
    [Range(0f, 1f)] public float cursorReleasePoseTime = 0f;

    [Header("回転の目印(機能のON/OFF: 操作・画面 の Show Rotate Hint。商品を落とすターンに商品のまわりに出す)")]
    [Tooltip("目印の色(透明度 A で薄くもできる)。再生中に変えてもすぐ反映")]
    public Color rotateHintColor = new Color(0.09f, 0.38f, 0.52f, 0.9f);
    [Tooltip("目印の大きさ(1 で輪の内側が商品の外側くらい)。再生中に変えてもすぐ反映")]
    public float rotateHintSize = 1.15f;
    [Tooltip("目印の大きさの上限(直径。ゲームの長さ。縦の画面の横幅はだいたい 10)。大きな商品はこれ以上大きくせず、商品と重なってよい。0 なら上限なし。再生中に変えてもすぐ反映")]
    public float rotateHintMaxSize = 3.5f;
    [Tooltip("矢印の太さ(1 で太め・0.6 くらいで細め)。再生中に変えてもすぐ反映")]
    [Range(0.2f, 2f)] public float rotateHintThickness = 0.65f;
    [Tooltip("目印を時計回りに回す速さ(度/秒。0 なら止める)。再生中に変えてもすぐ反映")]
    public float rotateHintSpin = 45f;
    [Tooltip("目印の位置のずれ(商品の真ん中から。X 右・Y 上)。再生中に変えてもすぐ反映")]
    public Vector2 rotateHintOffset = Vector2.zero;
    [Tooltip("目印の絵(空ならスクリプトで描いた矢印2本の輪)。白い絵を入れると Rotate Hint Color の色になる")]
    public Sprite rotateHintSprite;
    [Tooltip("商品の下に出す説明の文字(空なら出さない)。再生中に変えてもすぐ反映")]
    public string rotateHintLabel = "LB・RBで回転";   // 2026-12-04: LB でも回せるようにしたので、名前を変えて新しい文字にする(前の rotateHintText はシーンに「RBで回転」が残っていた)
    [Tooltip("説明の文字の色。再生中に変えてもすぐ反映")]
    public Color rotateHintTextColor = new Color(0.09f, 0.38f, 0.52f, 1f);
    [Tooltip("説明の文字の大きさ(1 でふつう)。再生中に変えてもすぐ反映")]
    public float rotateHintTextSize = 1f;
    [Tooltip("説明の文字の上下のずれ(プラスで上へ。ゲームの長さ)。再生中に変えてもすぐ反映")]
    public float rotateHintTextY = 0f;

    [Header("操作中の画面の枠(機能のON/OFF の Show Own / Shop Screen Frame)")]
    [Tooltip("枠の太さ(ゲームの長さ。縦の画面の横幅はだいたい 10)")]
    public float ownScreenFrameWidth = 0.3f;
    [Tooltip("棚の画面の枠の太さ")]
    public float shopScreenFrameWidth = 0.3f;
    [Tooltip("2人とも棚にいるとき、棚の画面の枠の左半分を 1P の色にする。OFF なら 左 = 2P・右 = 1P")]
    public bool shopFrameLeftIsP1 = true;

    [Header("棚の画面(画面2)。縦/横は「モニターの置き方」で決まる")]
    [Tooltip("縦のときの画面の横:縦の比率(9:16なら0.5625)。モニターが決まったら合わせる")]
    public float portraitAspect = 9f / 16f;
    [Tooltip("縦のときに映る横幅。小さいほど棚が大きく映る")]
    public float portraitViewWidth = 8f;
    [Tooltip("縦のとき、上を空ける割合(タイマー用。0.2なら上の2割)")]
    [Range(0f, 0.5f)] public float portraitTopSpace = 0.2f;
    [Tooltip("棚の画面のカメラの角度(度)。X=上下に傾ける(プラスで見下ろす)・Y=左右に振る・Z=画面を回す。棚の真ん中を中心に回る。全部0で真正面")]
    public Vector3 shopCameraAngle = Vector3.zero;
    [HideInInspector] public ShopOrientation shopOrientation = ShopOrientation.Landscape;

    [Header("棚の段と列(商品の数 = 段 x 列。再生中に変えてもすぐ反映)")]
    [Tooltip("縦のときの棚の列の数(横に並ぶ数)")]
    public int portraitColumns = 2;
    [Tooltip("縦のときの棚の段の数(縦に並ぶ数)")]
    public int portraitRows = 3;
    [Tooltip("横のときの棚の列の数")]
    public int landscapeColumns = 3;
    [Tooltip("横のときの棚の段の数")]
    public int landscapeRows = 2;

    [Header("棚の補充・スライド")]
    [Tooltip("取られてから補充されるまでの秒数")]
    public float refillDelay = 1.5f;
    [Tooltip("次の棚がスライドしてくるまでの秒数(スライドが終わってから数える)")]
    public float shelfSlideInterval = 8f;
    [Tooltip("棚がスライドする動きの秒数")]
    public float shelfSlideTime = 1f;
    [Tooltip("ON: 棚を止めずに、ずっと同じ速さでゆっくり流す(区切りなし。流れている間も取れる) / OFF: 前のように Shelf Slide Interval 秒ごとに棚1つぶんスライド")]
    public bool shelfScrollContinuous = true;
    [Tooltip("ずっと流すとき: 棚1つぶん流れるのにかかる秒数(大きいほどゆっくり)")]
    public float shelfScrollSectionTime = 12f;
    [Tooltip("ON: 画面のはし(壁)で見切れている商品も、手が届いている(見えている所にかざした)なら取れる / OFF: 全部が画面に映っている商品だけ取れる")]
    public bool shelfGrabCutOff = true;
    [Tooltip("ランクごとの、試合の始めの出やすさ(ランダム補充のとき)。Element 0 = ランク1 〜 Element 4 = ランク5。大きいほど出やすい(2 なら 1 の2倍)。0 なら出ない")]
    public float[] rankWeights = { 1f, 0.8f, 0.5f, 0.25f, 0.1f };
    [Tooltip("ランクごとの、試合の終わりの出やすさ。始め(Rank Weights)から、試合の進み具合に合わせて少しずつこの値になる(終盤ほど高いランクが出やすい)")]
    public float[] rankWeightsEnd = { 0.6f, 0.6f, 0.8f, 1.2f, 1.5f };
    [Tooltip("ランクごとの出始める時期(ランダム補充のとき)。0 = 試合の始めから・0.5 = 半分すぎてから・1 = 終わり。Element 0 = ランク1 〜 Element 4 = ランク5")]
    public float[] rankStartProgress = { 0f, 0f, 0.25f, 0.5f, 0.75f };

    [Header("フィーバー(前の高額ラッシュの区間。タイマーの高額商品の「?」から終わりまで。TwoPlayerShop2D.Fever.cs)")]
    [Tooltip("ON: 高額商品が並び始める所から終わりまでを「フィーバー」にする(画面のふちに虹色のもや・棚の商品の密度が高くなる・棚が速く流れる)")]
    public bool feverEnabled = true;
    [Tooltip("ON: フィーバー中、画面のふちに虹色のもやを出す")]
    public bool feverFrame = true;
    [Tooltip("ON: 虹色のもやを 1P/2P の画面にも出す(OFF なら棚の画面だけ)")]
    public bool feverFrameOnPlayers = true;
    [Tooltip("虹色のもやの太さ(画面の短いほうの長さの割合)")]
    public float feverFrameWidth = 0.05f;
    [Tooltip("虹色のもやの濃さ(0〜1)")]
    [Range(0f, 1f)] public float feverFrameAlpha = 0.85f;
    [Tooltip("虹色が、ふちに沿って流れる速さ")]
    public float feverFrameHueSpeed = 0.25f;
    [Tooltip("フィーバー中に棚が流れる速さ(いつもの何倍か)")]
    public float feverShelfSpeed = 1.35f;
    [Tooltip("フィーバー中に棚の段へ商品を足すときの、商品どうしのすき間(小さいほど詰まる)")]
    public float feverShelfGap = 0.12f;

    [Header("高額商品の予告(機能のON/OFF: 棚 の High Rank Notice。棚の画面のタイマーの下に右から左へ流す)")]
    [Tooltip("このランク以上の商品が出始めるときに予告する(4 ならランク4とランク5で1回ずつ)")]
    [Range(1, 5)] public int highRankNoticeFrom = 5;
    [Tooltip("出始める何秒前に予告するか")]
    public float highRankNoticeLead = 3f;
    [Tooltip("予告の文字。{rank} はランクの数字に置きかわる")]
    public string highRankNoticeText = "★ まもなく高額商品が棚に並ぶぞ！ ★";
    [Tooltip("予告の文字の色")]
    public Color highRankNoticeColor = new Color(1f, 0.85f, 0.2f);
    [Tooltip("文字が画面を右から左へ横切る秒数(小さいほど速い)")]
    public float highRankNoticeTime = 6f;
    [Tooltip("文字の高さのずらし(プラスで上。タイマーの下あたりが 0)")]
    public float highRankNoticeY = 0f;

    [Header("高額商品のオーラ(機能のON/OFF: 棚 の High Rank Aura。ランクの高い商品のまわりのモヤモヤの光)")]
    [Tooltip("このランク以上の商品にオーラを出す(1〜5)。再生中に変えてもすぐ反映")]
    [Range(1, 5)] public int auraFromRank = 5;
    [Tooltip("オーラの形。Silhouette = 商品の形をふちどる光が、ふくらみながら上へゆらゆら立ちのぼる(マンガのオーラ)。Flame = 炎のつぶ。再生中に変えてもすぐ反映")]
    public AuraStyle auraStyle = AuraStyle.Silhouette;
    [Tooltip("Silhouette: 立ちのぼる光の枚数")]
    public int auraSilhouetteLayers = 3;
    [Tooltip("Silhouette: 光が消えるまでにふくらむ大きさ(0.2 なら 1.2 倍まで)")]
    public float auraSilhouetteSpread = 0.2f;
    [Tooltip("Silhouette: 光が昇る高さ(商品の大きさの何倍か)")]
    public float auraSilhouetteRise = 0.35f;
    [Tooltip("Silhouette: 光が立ちのぼる速さ(1秒に何回)")]
    public float auraSilhouetteSpeed = 0.8f;
    [Tooltip("Silhouette: 光のふちの太さ(ゲームの長さ。商品はだいたい 1.4。大きな商品でも同じ太さ。次にオーラが出る商品から反映)")]
    public float auraSilhouetteWidth = 0.15f;
    [Tooltip("オーラの色(透明度 A で濃さ)。再生中に変えてもすぐ反映")]
    public Color auraColor = new Color(1f, 0.55f, 0f, 0.9f);   // 白い棚の上でも見えるように、濃いめのオレンジ(炎の途中の色・光の色)
    [Tooltip("オーラの大きさ(商品の大きさの何倍か)。再生中に変えてもすぐ反映")]
    public float auraSize = 1.6f;
    [Tooltip("オーラが脈打つ速さ(1秒に何回)。再生中に変えてもすぐ反映")]
    public float auraPulseSpeed = 1.2f;
    [Tooltip("オーラが脈打つ強さ(0 = 脈打たない 〜 1 = 大きく)。再生中に変えてもすぐ反映")]
    [Range(0f, 1f)] public float auraPulse = 0.15f;
    [Tooltip("オーラのゆらゆら回る速さ(度/秒)。再生中に変えてもすぐ反映")]
    public float auraSpin = 40f;
    [Tooltip("商品のふちから炎がゆらゆら昇る(ふわっとした炎のつぶを、ふちにすき間なく重ねる)。再生中に変えてもすぐ反映")]
    public bool auraFlame = true;
    [Tooltip("商品のまわりに丸いモヤモヤの光も出す(丸いので商品の形には合わない)。再生中に変えてもすぐ反映")]
    public bool auraGlow = false;
    [Tooltip("炎の生まれた所(ふち)の明るい芯の色。途中で Aura Color になる。再生中に変えてもすぐ反映")]
    public Color auraFlameCoreColor = new Color(1f, 0.95f, 0.55f, 0.95f);
    [Tooltip("炎の先の色(途中は Aura Color。A を 0 にすると先で消える)。再生中に変えてもすぐ反映")]
    public Color auraFlameTipColor = new Color(1f, 0.15f, 0f, 0f);
    [Tooltip("炎のつぶの大きさ(ゲームの長さ。商品の大きさに関係なく同じ。商品はだいたい 1.4)。再生中に変えてもすぐ反映")]
    public float auraFlameBlobSize = 0.55f;
    [Tooltip("炎の昇る高さ(ゲームの長さ。商品の大きさに関係なく同じ)。再生中に変えてもすぐ反映")]
    public float auraFlameRise = 0.55f;
    [Tooltip("炎のつぶの数(ふちの長さ 1 あたり。大きな商品はふちが長いので多くなる。1つの商品に 150 まで)。再生中に変えてもすぐ反映")]
    public float auraFlameDensity = 22f;
    [Tooltip("炎の速さ(1 でふつう・2 で2倍速)。再生中に変えてもすぐ反映")]
    public float auraFlameSpeed = 1f;
    [Tooltip("棚の上の商品に出す")]
    public bool auraOnShelf = true;
    [Tooltip("掴んで持ち運んでいる商品に出す")]
    public bool auraWhileHeld = true;
    [Tooltip("自分の画面に落とした商品・袋の中の商品に出す")]
    public bool auraInBag = false;

    [Header("おじゃまキッズ(妨害。試合中に子どもが出てきて、2人の袋に勝手に商品を1つずつ入れる)")]
    [Tooltip("おじゃまキッズを出す")]
    public bool kidEnabled = true;
    [Tooltip("ON: 子どもが右(2P の画面)から来るか左(1P の画面)から来るかを、毎回ランダムにする。OFF ならいつも右から")]
    public bool kidRandomSide = true;
    [Tooltip("見え方の確認: ON にすると、棚の画面(全身)と 1P・2P の画面(上半身)の真ん中に子どもを出しっぱなしにする。下の大きさ・高さの欄を再生中に変えるとすぐ動くので、見ながら合わせられる。決まったら OFF に戻す")]
    public bool kidPreview = false;
    [Tooltip("出てくる時(残り時間の秒数)。例: 90 と 45 なら、残り 1:30 と 0:45 に1回ずつ")]
    public float[] kidTimes = { 90f, 45f };
    [Tooltip("子どもの絵(空なら自動生成の子ども)。左向きの絵を想定(歩く向きに合わせて反転する)")]
    public Sprite kidSprite;
    [Tooltip("子どもの絵が右を向いているなら ON")]
    public bool kidSpriteFacesRight = false;
    [Tooltip("歩くアニメーションのコマ(順番にくり返す。空なら Kid Sprite だけで、弾んで揺れるだけ)。今は Assets/Kid の横向きの4コマ(Kid_side_c1 → p1 → c2 → p2。左を向いて歩く絵。右へ歩くときは反転)")]
    public Sprite[] kidWalkFrames;
    [Tooltip("商品を取る・袋に入れるときのポーズの絵(空なら歩く絵のまま)。今は Assets/Kid/Kid_act(腕を上げる)")]
    public Sprite kidActionSprite;
    [Tooltip("歩くアニメーションの速さ(1秒に何コマ)")]
    public float kidWalkFps = 8f;
    [Tooltip("子どもの色(絵にかける。白でそのまま)")]
    public Color kidColor = Color.white;
    [Tooltip("1つの画面を横切る秒数")]
    public float kidCrossTime = 2.5f;
    [Tooltip("商品を取る・袋に落とすときに立ち止まる秒数")]
    public float kidPauseTime = 0.6f;
    [Tooltip("棚の画面の子どもの背(全身。画面の高さの割合)。棚全体が映っているので、全身が入る大きさ")]
    public float kidShopHeight = 0.5f;   // 2026-11-24 プログラマー: もう少し大きく(0.38 → 0.5)
    [Tooltip("棚の画面で、子どもの足の高さ(画面の下から。画面の高さの割合)")]
    public float kidShopBottom = 0.02f;
    [Tooltip("袋の画面の子どもの背(全身の絵の長さ。画面の高さの割合)。袋は近いので大きく映って、上半身だけが見える(脚は画面の下へはみ出す)")]
    public float kidBagHeight = 0.75f;
    [Tooltip("袋の画面で、子どもの頭のてっぺんの高さ(画面の下から。画面の高さの割合)")]
    public float kidBagHeadTop = 0.45f;

    [Header("袋あらしのおばあさん(妨害。ランダムな1人の袋の前に立って、ガサゴソして、商品を1つ抜き取っていく)")]
    [Tooltip("袋あらしのおばあさんを出す")]
    public bool grannyEnabled = true;
    [Tooltip("ON: おばあさんは勝っているほう(袋の合計金額が多いほう。同じならランダム)の袋から取る / OFF: ランダムな1人")]
    public bool grannyTargetsLeader = true;
    [Tooltip("見え方の確認: ON にすると、1P・2P の画面の袋の前に、おばあさんを出しっぱなしにする。下の大きさ・高さの欄を再生中に変えるとすぐ動く。決まったら OFF に戻す")]
    public bool grannyPreview = false;
    [Tooltip("出てくる時(残り時間の秒数)。例: 65 と 20 なら、残り 1:05 と 0:20 に1回ずつ(そのたびに 1P か 2P をランダムに選ぶ)")]
    public float[] grannyTimes = { 65f, 20f };
    [Tooltip("試しに出す: 再生中に ON にすると、すぐ 1P の画面に出す(演出を確かめる用。出したら OFF に戻る)")]
    public bool grannyTestNow = false;
    [Tooltip("ノイズの演出: ON なら、出てくる前にその人の画面全体にノイズが走り、ときどき砂嵐が出て、収まると目の前にいる。去るときもノイズで消える。OFF なら外側から歩いてくる")]
    public bool grannyGlitch = true;
    [Tooltip("ノイズの演出: 出てくるときのノイズの秒数")]
    public float grannyNoiseInTime = 1.2f;
    [Tooltip("ノイズの演出: 消えるときのノイズの秒数")]
    public float grannyNoiseOutTime = 0.8f;
    [Tooltip("ノイズの演出: ノイズの途中、どこからおばあさんがチラチラ見え始めるか(出てくるとき)/ どこで消えるか(消えるとき)。0〜1")]
    [Range(0f, 1f)] public float grannyNoiseShowAt = 0.6f;
    [Tooltip("ノイズの演出: 色のついたブロック・横に走る線の数")]
    public int grannyNoiseLineCount = 24;
    [Tooltip("ノイズの演出: チカチカする緑の文字(ERROR・SYSTEM HACKED など)の数(0 で出さない)")]
    public int grannyHackTextCount = 6;
    [Tooltip("ノイズの演出: ブロック・線の濃さ(0〜1)")]
    [Range(0f, 1f)] public float grannyNoiseLineAlpha = 0.7f;
    [Tooltip("ノイズの演出: 砂嵐が出やすさ(0〜1。0.08秒ごとに、この確率で出る。ノイズが強いときほど出やすい)")]
    [Range(0f, 1f)] public float grannyStaticChance = 0.35f;
    [Tooltip("ノイズの演出: 砂嵐の濃さ(0〜1)")]
    [Range(0f, 1f)] public float grannyStaticAlpha = 0.85f;
    [Tooltip("ノイズの演出: おばあさんがいる間も出し続ける弱いノイズの強さ(0 で出さない・1 でいちばん強い)")]
    [Range(0f, 1f)] public float grannyIdleNoise = 0.2f;
    [Tooltip("ノイズの演出: ノイズの音(ザーッ)も鳴らす(大きさは Granny Rustle Volume の 6割)")]
    public bool grannyNoiseSound = true;
    [Tooltip("叫び: 目の前に出てきたときに、「アビダ」を出す")]
    public bool grannyBubble = true;
    [Tooltip("叫び: マンガの「ドン」のような、ギザギザの形と太い文字をひとつ、叩きつけるように大きく出す(いる間ずっと)。OFF なら丸い吹き出し")]
    public bool grannyShoutStyle = true;
    [Tooltip("吹き出しの文字")]
    public string grannyBubbleText = "アビダ";
    [Tooltip("吹き出し: ガサゴソの間も何回も叫ぶ(場所・大きさ・傾きを少しずつ変えて、何個も出す)")]
    public bool grannyBubbleRepeat = false;   // 2026-11-24 プログラマー: 大きく一つでいい(Granny Shout Style)
    [Tooltip("吹き出し: 何秒ごとに叫ぶか")]
    public float grannyBubbleInterval = 0.35f;
    [Tooltip("吹き出し: 2回目からの吹き出しが、どのくらい散らばるか(画面の大きさの割合)")]
    public float grannyBubbleSpread = 0.2f;
    [Tooltip("吹き出しを出しておく秒数(2回目からは 6割)")]
    public float grannyBubbleTime = 1.2f;
    [Tooltip("吹き出しの大きさ(1 でふつう)")]
    public float grannyBubbleSize = 1.1f;
    [Tooltip("吹き出しの位置(画面の真ん中から。画面の大きさの割合。X 右・Y 上。2P は左右反対)")]
    public Vector2 grannyBubblePosition = new Vector2(0f, 0.28f);
    [Tooltip("吹き出しの文字の色")]
    public Color grannyBubbleTextColor = new Color(0.1f, 0.1f, 0.1f, 1f);
    [Tooltip("おばあさんの絵(空なら Assets/Resources/Granny/Granny_back。Claude が描いた後ろ姿)")]
    public Sprite grannySprite;
    [Tooltip("おばあさんの大きさ(絵の縦。画面の高さの割合)。袋の前に立って、大きな背中で袋を隠すくらい")]
    public float grannyHeight = 1.35f;   // 2026-11-24 プログラマー: もっと大きく
    [Tooltip("絵の下のはしの高さ(画面の下から。画面の高さの割合。マイナスで足が画面の外)")]
    public float grannyBottom = -0.2f;
    [Tooltip("背景: おばあさんがいる間、その人の画面の背景を砂漠にする")]
    public bool grannyDesert = true;
    [Tooltip("背景: 砂漠の絵(空ならスクリプトで描いた砂漠。画面いっぱいに広げる)")]
    public Sprite grannyDesertSprite;
    [Tooltip("歩いてくる・去る秒数")]
    public float grannyEnterTime = 0.7f;
    [Tooltip("袋の前でガサゴソする秒数")]
    public float grannyStirTime = 2f;
    [Tooltip("ガサゴソで、袋の中の商品をはじく強さ")]
    public float grannyStirPower = 2.5f;
    [Tooltip("ガサゴソのときの袋の揺れの強さ(キックの揺れと同じ。0 で揺れない)")]
    public float grannyShake = 0.3f;
    [Tooltip("ガサゴソの音(空ならスクリプトで作った、袋をこするような音)")]
    public AudioClip grannyRustleClip;
    [Tooltip("ガサゴソの音の大きさ(0 で鳴らさない)")]
    [Range(0f, 1f)] public float grannyRustleVolume = 0.8f;
    [Tooltip("「ガサゴソ」の文字も出す")]
    public bool grannyRustleText = true;
    [Tooltip("「ガサゴソ」の文字の色")]
    public Color grannyRustleTextColor = new Color(1f, 0.95f, 0.4f, 1f);
    [Tooltip("「ガサゴソ」の文字の大きさ(1 でふつう)")]
    public float grannyRustleTextSize = 1.6f;

    [Header("近づいてくる影(子ども・おばあさんが出てくる少し前に、袋の画面のはしから影がのぞく。TwoPlayerShop2D.Approach.cs)")]
    [Tooltip("ON: 子ども・おばあさんが出てくる少し前から、袋の画面のはし(来る側)にその人の形の黒い影を出して、近づいてくるのを知らせる")]
    public bool approachShadow = true;
    [Tooltip("ON: おばあさんの知らせを、影の代わりに、子どもと同じ警告マーク(おばあさんの顔と「!」の丸いマークが点滅)にする。OFF なら影")]
    public bool approachGrannyIcon = false;
    [Tooltip("おばあさんの警告マークの中の顔の絵(空ならスクリプトで描いた、白髪のおだんごと丸めがねの顔)")]
    public Sprite approachGrannyWarningFace;
    [Tooltip("影を出し始める、出てくる何秒前か")]
    public float approachShadowTime = 4f;
    [Tooltip("影の色(a = 濃さ)")]
    public Color approachShadowColor = new Color(0f, 0f, 0f, 0.75f);
    [Tooltip("出てくる直前に、影が画面の中へどこまでのぞくか(その人の横幅の割合)")]
    public float approachShadowPeek = 0.35f;
    [Tooltip("ON: 子どもにも影を出す(OFF なら、子どもは擬音だけ。影はおばあさんだけ)")]
    public bool approachKidShadow = false;
    [Tooltip("ON: 子どもが来る前に、1P・2P の画面の右のはし(子どもが出てくる高さ)に、子どもの顔と「!」の丸いマークを点滅させる(近づくほど速く)。横に、来る向きの矢印「<<<」")]
    public bool approachKidWarning = true;
    [Tooltip("警告マークの中の顔の絵(空ならスクリプトで描いた、帽子の子どもの顔)")]
    public Sprite approachKidWarningFace;
    [Tooltip("警告マークの大きさ(直径。袋の画面の横幅の割合)")]
    public float approachKidWarningSize = 0.2f;
    [Tooltip("ON: 子どもが来る前に、1P・2P の画面の右のはしから、子どものボールが机の上を転がってきて止まる(初め OFF。警告マークに変えた)")]
    public bool approachKidBallOn = false;
    [Tooltip("ボールの絵(空ならスクリプトで描いたボール)")]
    public Sprite approachBallSprite;
    [Tooltip("ボールの大きさ(直径。袋の画面の横幅の割合)")]
    public float approachBallSize = 0.12f;
    [Tooltip("ボールが止まる所(右のはしから、袋の画面の横幅の割合だけ内側)")]
    public float approachBallStop = 0.25f;
    [Tooltip("ON: 同じ間、来る側の画面のはしに足音の文字(擬音)をぽん、ぽんと出す。近づくほど大きく・内側に")]
    public bool approachWords = true;
    [Tooltip("ON: 子どもの足音の文字を、出てきた子どもが歩いている間、子どもについていくように出す")]
    public bool approachKidFollowWords = true;
    [Tooltip("ON: 子どもの足音の文字を、来る前に画面のはしにも出す(OFF なら、子どもについていく足音だけ)")]
    public bool approachKidEdgeWords = false;
    [Tooltip("子どもの足音の文字")]
    public string approachKidWord = "タッ";
    [Tooltip("子どもの足音の文字を出す間かく(秒。小さいほど速く走ってくる感じ)")]
    public float approachKidWordInterval = 0.3f;
    [Tooltip("子どもの足音の文字の色")]
    public Color approachKidWordColor = new Color(1f, 0.55f, 0.1f, 1f);
    [Tooltip("おばあさんの足音の文字")]
    public string approachGrannyWord = "コツ";
    [Tooltip("おばあさんの足音の文字を出す間かく(秒)")]
    public float approachGrannyWordInterval = 0.7f;
    [Tooltip("おばあさんの足音の文字の色")]
    public Color approachGrannyWordColor = new Color(0.75f, 0.45f, 1f, 1f);
    [Tooltip("足音の文字の大きさ(1 でふつう)")]
    public float approachWordSize = 1.8f;

    [Header("キックのチュートリアル(段ボールイベント。試合の始めから決まった秒数で、棚を段ボールでふさぐ。2人ともキックすると開く)")]
    [Tooltip("ON: 段ボールイベントを出す")]
    public bool boxEventEnabled = true;
    [Tooltip("試合が始まってから、段ボールで棚をふさぐまでの秒数")]
    public float boxEventTime = 20f;
    [Tooltip("ON: 始まるときに、2人ともキックのゲージを満タンにする(キックを知らなくても蹴れるように)")]
    public bool boxEventGiveCharge = true;
    [Tooltip("ON: 段ボールイベントの間は、制限時間を止める")]
    public bool boxEventPauseTimer = true;
    [Tooltip("(今は使っていない。段ボールイベントの揺れの強さは Box Event After Shake / Box Event After Screen Shake)")]
    public float boxEventShakeBoost = 2f;
    [Tooltip("ON: 段ボールイベントの前は、キックの表示(足のマーク・ランプ)を出さず、キックもできない")]
    public bool boxEventHideKickUntil = true;
    [Tooltip("ON: 段ボールイベントの間、1P/2P の画面を暗くして、キックの表示のまわりだけ丸く明るくする")]
    public bool boxEventSpotlight = true;
    [Tooltip("キックのチュートリアルの間は、2人の手(カーソル)を出さない(棚のスライドと、棚の献立のマークもこの間は止める・出さない)")]
    public bool boxEventHideHands = true;
    [Tooltip("暗くする濃さ(0〜1)")]
    [Range(0f, 1f)] public float boxEventSpotlightDark = 0.75f;
    [Tooltip("段ボールイベントの間、キックのゲージを 0 から1つずつためる間隔(秒。ゆっくりたまるのを見せる)")]
    public float boxEventFillStep = 0.4f;
    [Tooltip("ゲージが満タンになったら、それぞれの画面に出す文字")]
    public string boxEventKickText = "Xボタンを押して蹴れ！";
    [Tooltip("2人とも蹴って足が届いたら、真ん中の棚の画面を暗くして、2人の袋を揺らす秒数(揺れが収まってから明るく戻して段ボールを吹き飛ばす。キックで袋の商品が揺れることに気付いてもらうため)。この間は棚も動かず、2人とも操作できない。0 なら暗くせず、前のように「棚が開いた！」を少し出すだけ")]
    public float boxEventAfterDarkTime = 3f;
    [Tooltip("棚の画面が暗い間、2人の袋をずっと揺らし続ける強さ(キックの揺れ Kick Shake Max の何倍か。大きいと商品がこぼれる。0 なら揺らさない)")]
    public float boxEventAfterShake = 0.5f;
    [Tooltip("棚の画面が暗い間、2人の袋の画面(カメラ)をずっと揺らし続ける強さ(Kick Screen Shake の何倍か。0 なら揺らさない)")]
    public float boxEventAfterScreenShake = 0.5f;
    [Tooltip("ON: 段ボールイベントの間ずっと(段ボールが出て、キックのゲージがたまる所から)、真ん中の棚の画面を暗くしておく。袋の揺れが収まって段ボールが消えるときに明るく戻す(暗さは Box Event After Dark Amount。袋の画面に目を向けてもらうため)")]
    public bool boxEventDarkShop = true;
    [Tooltip("そのときの棚の画面の暗さ(0〜1)")]
    [Range(0f, 1f)] public float boxEventAfterDarkAmount = 0.75f;
    [Tooltip("そのときに、棚の画面と 1P/2P の画面に出す文字")]
    public string boxEventShakeText = "キックすると\n相手の袋の商品が揺れる！";

    [Header("積み上げでカメラを上げる(袋の商品が線を超えたら、その人の袋の画面のカメラを上げる。手と UI は画面の同じ位置のまま)")]
    [Tooltip("ON: 袋に積んだ商品のてっぺんが線(Stack Camera Line)を超えたら、超えた分だけカメラを上げる(手のカーソルも一緒に上がるので、高い山の上から落とせる)")]
    public bool stackCamera = true;
    [Tooltip("カメラが上がり始める線の高さ(画面の下を 0・上を 1)。積んだ商品のてっぺんが、画面のこの高さより上に来ないようにカメラを上げる。再生中に変えてもすぐ反映")]
    [Range(0f, 1f)] public float stackCameraLine = 0.6f;
    [Tooltip("線を画面に出す(Bag Frame Visible の赤い枠と同じく、確かめる用。決まったら OFF)")]
    public bool stackCameraLineVisible = false;
    [Tooltip("線の色")]
    public Color stackCameraLineColor = new Color(1f, 0.9f, 0.1f, 0.9f);
    [Tooltip("カメラが上がる・下がる速さ(1秒あたりのゲームの長さ)")]
    public float stackCameraSpeed = 3f;
    [Tooltip("ON: カメラを動かすのは、その人が棚で商品を選んでいる間だけ(袋の画面を操作している間・落とした直後は動かさない) / OFF: いつでも動かす")]
    public bool stackCameraOnlyWhileAway = false;
    [Tooltip("山の高さに数えるのは、この秒数止まったままの商品だけ(落ちている途中・跳ねている商品でカメラが動かないように)")]
    public float stackCameraRestTime = 0.5f;
    [Tooltip("ON: 積み上げが進むごとにカメラも追従して上がる(止まった山のてっぺんが、いつも線の高さに来る。Stack Camera Once / Rise / Step は使わない) / OFF: 下の欄の決め方(1回だけ・決まった高さ)")]
    public bool stackCameraFollow = true;
    [Tooltip("線を越えている割合で上げる: 袋の幅のこの割合(0.8 = 8割)以上が線を越えたらカメラを上げる(ネギを1本立てただけでは上がらない)。0 にすると前の決め方(いちばん高い所・左右の低いほう)")]
    [Range(0f, 1f)] public float stackCameraCoverRatio = 0.8f;
    [Tooltip("ON: 積んだ商品のいちばん高い所が、商品を入れる高さ(手のカーソル)に近づいたら、割合に関係なくカメラを上げる(持っている商品と山が重ならないように)")]
    public bool stackCameraKeepClear = true;
    [Tooltip("そのときの、持っている商品の下と山のてっぺんのあいだのすき間(ゲームの長さ)")]
    public float stackCameraClearMargin = 0.5f;
    [Tooltip("ON: 積んだ商品が袋の絵の上のはしを超えるまでは、カメラを上げない(袋の中に詰めているうちは動かさない。袋の外まで積み上げたら上げる)")]
    public bool stackCameraFromBagTop = true;
    [Tooltip("ON: 積んだ商品のてっぺんが、商品を持つカーソル(袋の画面の手)より Stack Camera Cursor Gap だけ下まで来たら上げる(いつもカーソルの下に余裕がある。線・袋の絵の上のはし・左右の低いほうは使わない) / OFF: 線(Stack Camera Line)で決める")]
    public bool stackCameraNearCursor = true;
    [Tooltip("ON: 袋の左半分と右半分の、低いほうの高さで決める(片方だけ高く積んでも上げない) / OFF: いちばん高い所で決める")]
    public bool stackCameraBothSides = true;
    [Tooltip("商品を持つカーソルと山のてっぺんのあいだを、少なくともこれだけ空ける(画面の高さの割合)。Stack Camera Near Cursor が ON なら、山がここまで来たら上げる。OFF なら、線をこれより上にしてもここで止まる")]
    [Range(0f, 1f)] public float stackCameraCursorGap = 0.25f;
    [Tooltip("追従するとき、山のてっぺんより少し多めに上げる量(画面の高さの割合)")]
    [Range(0f, 0.5f)] public float stackCameraFollowLead = 0.08f;
    [Tooltip("Stack Camera Follow が OFF のとき: ON = カメラを上げるのは1回だけ(一度上がったら、それ以上積んでも上げない) / OFF: 山がまた Stack Camera Step だけ高くなったら、また上げる")]
    public bool stackCameraOnce = true;
    [Tooltip("上がる高さ(画面の高さに対する割合。0.3 なら画面の3割ぶん上がる)。0 にすると、超えた分 + Stack Camera Step だけ上げる")]
    [Range(0f, 1f)] public float stackCameraRise = 0.3f;
    [Tooltip("Stack Camera Rise が 0 のとき: 線を超えたとき、超えた分よりこれだけ多めに上げる(ゲームの長さ)。そのあとは、山がまたこの分だけ高くなるまで動かさない")]
    public float stackCameraStep = 2f;
    [Tooltip("ON: 山が低くなったら(こぼれた・取られた)カメラを下げる / OFF: 一度上げたら下げない")]
    public bool stackCameraGoDown = false;
    [Tooltip("下げるのは、山のてっぺんが線よりこれだけ低くなってから(ゲームの長さ。少しの上下でガタガタしないように)")]
    public float stackCameraDownMargin = 1f;
    [Tooltip("カメラを上げる量の最大(ゲームの長さ)")]
    public float stackCameraMaxShift = 20f;

    [Header("サイバーパンク風(かくしコマンド。エントリー画面で数字キーを Cyber Code の順に打つと切り替わる)")]
    [Tooltip("サイバーパンク風の見た目にする(再生中に変えるとすぐ切り替わる。かくしコマンドでも ON/OFF する)")]
    public bool cyberTheme = false;
    [Tooltip("かくしコマンド(エントリー画面で、この数字を順に打つ。上の列・テンキーどちらでも)")]
    public string cyberCode = "2077";
    [Tooltip("切り替わるときに、3つの画面に走るノイズの秒数")]
    public float cyberGlitchTime = 1.5f;
    [Tooltip("サイバーパンク風のときの、画面の背景の色")]
    public Color cyberBackColor = new Color(0.04f, 0.02f, 0.09f);
    [Tooltip("1P/2P の画面の奥の絵(空ならスクリプトで描いたネオンの街と光る床)")]
    public Sprite cyberBackgroundSprite;
    [Tooltip("3つの画面にうっすら出す走査線の濃さ(0 で出さない)")]
    [Range(0f, 1f)] public float cyberScanAlpha = 0.25f;
    [Tooltip("ときどき出る小さなノイズの出やすさ(1フレームあたり。0 で出さない)")]
    [Range(0f, 0.3f)] public float cyberIdleGlitch = 0.03f;

    [Header("特殊モード: ネオン射撃(サイバーパンク風のままエントリーすると、詰め放題の代わりに遊ぶ射的ミニゲーム)")]
    [Tooltip("ON: サイバーパンク風のときは射的ミニゲームを遊ぶ / OFF: サイバーパンク風でも詰め放題バトル")]
    public bool shooterMode = true;
    [Tooltip("真ん中の画面とエントリー画面に出す名前")]
    public string shooterTitle = "ネオン・シュートアウト";
    [Tooltip("制限時間(秒)")]
    public float shooterTime = 60f;
    [Tooltip("的の絵(空ならスクリプトで描いた、積み重なった四角いロボット)")]
    public Sprite shooterTargetSprite;
    [Tooltip("的の高さ(画面の短いほうの長さに対する割合)")]
    public float shooterTargetSize = 0.2f;
    [Tooltip("1つの画面に同時に出る的の数(最大)")]
    public int shooterMaxTargets = 4;
    [Tooltip("的が出てくる間隔(秒。終わりに近づくほど半分まで短くなる)")]
    public float shooterSpawnInterval = 1.2f;
    [Tooltip("的をこわすのに当てる回数(だいたい。±1 ばらつく)")]
    public int shooterTargetHp = 4;
    [Tooltip("的が出ている秒数(こわせなかったら引っこむ)")]
    public float shooterTargetLife = 7f;
    [Tooltip("照準の速さ(1秒に画面の短いほうの何倍動くか)")]
    public float shooterAimSpeed = 0.9f;
    [Tooltip("弾の数(かくれると補充)")]
    public int shooterAmmo = 20;
    [Tooltip("撃つ間隔(秒。A を押しているあいだ、この間隔で撃ち続ける)")]
    public float shooterFireRate = 0.1f;
    [Tooltip("かくれてから弾が満タンになるまでの秒数")]
    public float shooterReloadTime = 1f;
    [Tooltip("的が撃ってくる前に、赤い輪が出る秒数(この間にかくれればガード)")]
    public float shooterAttackWarn = 1f;
    [Tooltip("顔を出しているときに撃たれたら減る点数")]
    public int shooterHitPenalty = 50;
    [Tooltip("撃たれたあと、撃てない秒数")]
    public float shooterStunTime = 0.8f;
    [Tooltip("射撃の音(スクリプトで作る短い音)を鳴らす")]
    public bool shooterSound = true;
    [Tooltip("マウスでも遊べる(マウスがのっている画面の照準がマウスの場所へ。左クリックで撃つ。エントリー画面では左クリックで参加)")]
    public bool shooterMouse = true;
    [Range(0f, 1f)] public float shooterVolume = 0.6f;

    [Header("棚の見た目(画像か3Dモデルを入れると、仮の棚の代わりに出る)・棚の商品の位置")]
    [Tooltip("仮の棚の背板の色")]
    public Color shelfBackColor = new Color(0.35f, 0.24f, 0.15f);
    [Tooltip("仮の棚の柱・段の板の色")]
    public Color shelfBoardColor = new Color(0.62f, 0.45f, 0.28f);
    [Tooltip("段の板の厚さ(商品はこの上に乗る)")]
    public float shelfBoardThickness = 0.25f;
    [Tooltip("棚の画像。入れると仮の棚の代わりに、棚の範囲いっぱいに引き伸ばして出す。商品の位置は段と列で決まるので、絵の板の位置と段の数を合わせる")]
    public Sprite shelfSprite;
    [Tooltip("棚の3Dモデル(プレハブ)。入れると仮の棚・画像の代わりに、棚の範囲に収まる大きさで商品の奥に出す。暗く・黒く見えたらマテリアルを Unlit にする")]
    public GameObject shelfModel;
    [Tooltip("3Dモデルの位置のずらし")]
    public Vector3 shelfModelOffset = Vector3.zero;
    [Tooltip("3Dモデルの向き(度)。正面がこちらを向かないときに変える(例: Y を 180)")]
    public Vector3 shelfModelRotation = Vector3.zero;
    [Tooltip("3Dモデルの大きさ。X=横・Y=縦・Z=奥行きを別々に変えられる(全部1なら棚の範囲にちょうど収まる)")]
    public Vector3 shelfModelScale = Vector3.one;
    [Tooltip("棚の商品(と値札)を、まとめてずらす。X=右・Y=上(マスの並びはそのまま。棚の見た目は動かない)。再生中に変えてもすぐ反映")]
    public Vector2 shelfProductOffset = Vector2.zero;
    [Tooltip("ON: 棚の商品をばらばらの向きに置く / OFF: まっすぐ置く。再生中に変えてもすぐ反映")]
    public bool shelfMessy = true;
    [Tooltip("ON: 棚の商品の横の位置をばらつかせる(マスにそろえない。隣と重ならない範囲) / OFF: マスの真ん中にそろえて置く。Shelf Messy とは別に切り替えられる。再生中に変えてもすぐ反映")]
    public bool shelfMessyScatter = true;
    [Tooltip("ON: 1マスに入りきらない大きな商品は、傾けずにまっすぐ置き、かかっている隣・上の段のマスを空ける(ほかの商品とかぶらない。その商品が取られたら空いたマスに補充) / OFF: いちばんはみ出しが小さい向きにする(少しかぶる)")]
    public bool shelfBigNoOverlap = true;
    [Tooltip("ON: マス(列)をやめて、段ごとに商品の幅に合わせて左から詰めて並べる(大きな商品は広く使う。空いた列ができない。背の高い商品の上は空ける) / OFF: 前のマスごとの置き方")]
    public bool shelfPacked = true;
    [Tooltip("詰めて並べるとき: 商品どうしのすき間(小さいほど詰まる。余った幅は、すき間に少しずつ足す)")]
    public float shelfPackGap = 0.05f;
    [Tooltip("詰めて並べるとき: 1段に試す商品の数 = 列の数(Portrait Columns) x この値。大きいほどたくさん詰まる(入りきらない分は棚に出さない)")]
    public int shelfPackCapacity = 3;
    [Tooltip("棚の商品を乱雑に置く: 回す角度の最大(度。商品ごとに -この値 〜 +この値 のどれか。180 でどの向きにもなる(360度)。0 でまっすぐ)。" +
             "隣の商品と重ならない向きを選ぶ(どの向きでも1マスに入らない大きな商品は、いちばん幅の狭い向き)")]
    [Range(0f, 180f)] public float shelfMessyAngleMax = 180f;
    [Tooltip("棚の商品を乱雑に置く: 横の位置のばらつき(0〜1。1 マスの中の空いている所を、どれだけ使うか。1 で端から端まで。隣と重ならない範囲だけ動く)")]
    [Range(0f, 1f)] public float shelfMessySpread = 1f;
    [Tooltip("棚の商品(と値札)を、段ごとにずらす。Element 0 が一番上の段、1 がその下…(X=右・Y=上)。Shelf Product Offset に足す。段の数だけ要素を増やす。再生中に変えてもすぐ反映")]
    public Vector2[] shelfRowOffsets = new Vector2[0];

    [Header("商品の一覧(棚の左上から順に並ぶ。画像・3Dモデルは各商品の Sprite / Model に入れる)")]
    [Tooltip("1行が商品1つ(名前・ランク・金額・献立の食材か・仮の図形・画像・3Dモデル)。棚のマス(段 x 列)より多いぶんは棚に出ない。並べたい順に入れ替える。空にすると前の設定(Product Shapes など)を使う")]
    public ProductInfo[] productList = ProductInfo.Defaults();
    [Tooltip("商品のステータスの表(CSV)。入れると、再生を始めたときに、商品名が同じ商品の値段・ランク・献立の食材・重さ・割れる・割れる重さ・大きさ・モデルの大きさを表の値にする(空のマスはそのまま)。画像・3Dモデルは上の一覧のまま。Excel では「CSV UTF-8(コンマ区切り)」で保存する")]
    public TextAsset productCsv;
    // 表の重さがグラム(見出しに g が付いている)のとき、何グラムを重さ 1 にするか。
    // 今の表は見出しが「重さ」(g なし)で使わないので、Inspector には出さない(2026-11-17 プログラマー: 決めるのに邪魔)
    [HideInInspector] public float csvGramsPerWeight = 100f;
    // 前の設定(商品の一覧が空のときだけ使う。Inspector には出さない)
    [HideInInspector] public ProductShape[] productShapes = {
        ProductShape.Square, ProductShape.Triangle, ProductShape.Rectangle,
        ProductShape.LShape, ProductShape.Hexagon, ProductShape.TShape
    };
    [HideInInspector] public Sprite[] productSprites = new Sprite[6];
    [HideInInspector] public float productImageSize = 2f;   // 前の設定(今は productSize を使う)

    [Header("3Dモデルの商品の大きさ・画像の商品の当たり判定")]
    [Tooltip("OFF: どのモデルも、縦横の長いほうがふつうの商品の大きさになる(モデルどうしの大きさの違いは無くなる)。ON: もらったモデルの大きさのまま出す(x Model Unit Scale)。どちらも、さらに一覧の Model Size をかける")]
    public bool modelOriginalSize = false;
    [Tooltip("Model Original Size が ON のとき、モデルの大きさにかける倍率(モデルの1メートル = ゲームの何マスか。ゲームの商品はだいたい 1.4 マス)")]
    public float modelUnitScale = 1f;
    [Tooltip("形をどれだけ大まかにするか(画像の大きさに対する割合)。小さいほど画像の形に近いが重くなる")]
    [Range(0.005f, 0.1f)] public float imageColliderDetail = 0.02f;
    [Tooltip("当たり判定の点の数の上限。多いほど画像の形に近いが重くなる")]
    [Range(4, 64)] public int imageColliderMaxPoints = 24;

    [Header("落下(物理)・重さ・割れる商品")]
    [Tooltip("重力の強さ(大きいほど速く落ちる)")]
    public float gravityScale = 2f;
    [Tooltip("ONなら、落下中に商品が回転しない")]
    public bool freezeRotation = false;
    [Tooltip("ON なら、商品ごとの重さを物理の重さ(mass)にも使う(重い商品ほど下の商品を強く押す)。OFF なら全部同じ重さで動く(袋のふちをすり抜けにくい)。袋が破れる重さはどちらでも同じ")]
    public bool weightAffectsPhysics = false;
    [Tooltip("重さが Break Load を超えた状態がこの秒数続いたら割れる(落ちてきた瞬間の衝撃では割れないように)")]
    public float breakHoldTime = 0.3f;

    [Header("机の見た目(1P/2Pの画面。画像か3Dモデルを入れると、仮の机の代わりに出る)")]
    [Tooltip("机の画像。入れると仮の机の代わりに、画面に見えている机の幅で出す(縦横の比率はそのまま・上の面を机の高さに)。当たり判定は今までどおり")]
    public Sprite deskSprite;
    [Tooltip("机の3Dモデル(プレハブ)。入れると画像より優先して出す(机の幅に合わせ、上の面を机の高さに)。当たり判定は今までどおり")]
    public GameObject deskModel;
    [Tooltip("机の3Dモデルの向き(度)。プレハブの向きの上に足す")]
    public Vector3 deskModelRotation = Vector3.zero;
    [Tooltip("机の画像・3Dモデルの大きさ。X=横・Y=縦・Z=奥行き(全部1で机の幅ぴったり)。再生中に変えてもすぐ反映")]
    public Vector3 deskVisualScale = Vector3.one;
    [Tooltip("机の画像・3Dモデルの位置のずらし。X=右・Y=上・Z=奥(見た目だけ。当たり判定は動かない)。再生中に変えてもすぐ反映")]
    public Vector3 deskVisualOffset = Vector3.zero;
    [Tooltip("机は2人の共通の机なので、机の端がいつも画面の外に見切れるように、机の画像・3Dモデルを横だけ伸ばす(カメラを引いたときの幅 x Bag Lift Camera Zoom の、さらに Desk Cover Margin 倍)")]
    public bool deskCoverZoom = true;
    [Tooltip("Desk Cover Zoom のとき、さらに横を何倍に伸ばすか(机の端がいつも画面の外に見切れるように。1.2 なら左右に1割ずつはみ出す)")]
    public float deskCoverMargin = 1.2f;
    [Tooltip("机の当たり判定(商品が落ちて乗る床)を見せる。机の画像・3Dモデルがあっても重ねて出すので、見た目と当たり判定を合わせるときに使う。再生中に変えてもすぐ反映")]
    public bool deskHitVisible = false;
    [Tooltip("机の当たり判定を見せるときの色と透明度")]
    public Color deskHitColor = new Color(1f, 0.2f, 0.2f, 0.6f);
    [Tooltip("机の当たり判定だけの、幅・厚さの足し引き。X=幅・Y=厚さ(ゲームの長さ。上の面はそのままで、厚さは下へ)。机の見た目は変わらない。再生中に変えてもすぐ反映")]
    public Vector2 deskHitSize = Vector2.zero;
    [Tooltip("机の当たり判定だけの、位置のずらし。X=右・Y=上(ゲームの長さ)。机の見た目と袋は動かない。再生中に変えてもすぐ反映")]
    public Vector2 deskHitOffset = Vector2.zero;

    [Header("レジ袋(1P/2Pの画面。大きさ・左右の位置は Portrait Layout の中)")]
    [Tooltip("袋のふちの太さ")]
    public float bagWallThickness = 0.3f;
    [Tooltip("袋の左右のふちの当たり判定を、見た目より外側へ厚くする長さ(商品がふちをすり抜けないように。見た目は変わらない)")]
    public float bagWallOuterThickness = 0.6f;
    [Tooltip("ON: 外側へ厚くした分(Bag Wall Outer Thickness)を、下は厚く・上へ行くほど細くなる坂にする(てっぺんは見た目の太さ)。ふちの上や外側に商品が乗って止まらず、袋の外へすべり落ちる / OFF: 上から下まで同じ厚さ(前の形)")]
    public bool bagWallOuterSlope = true;
    public Color bagColor = new Color(1f, 1f, 1f, 0.85f);
    [Tooltip("袋(当たり判定ごと)の位置のずらし。X=右・Y=上(ゲームの長さ。0.1 ずつくらいで細かく動かせる)。Y をプラスにすると袋が机から浮く。袋の画像も一緒に動く。再生中に変えてもすぐ反映")]
    public Vector2 bagPositionOffset = Vector2.zero;
    [Tooltip("当たり判定の袋(商品が入る範囲)だけの、幅・高さの足し引き。X=幅・Y=高さ(ゲームの長さ。袋の画像は変わらない)。底はそのままで上へ伸びる。Bag Frame Visible を ON にして合わせる。再生中に変えてもすぐ反映")]
    public Vector2 bagHitSize = Vector2.zero;
    [Tooltip("当たり判定の袋(商品が入る範囲)だけの、位置のずらし。X=右・Y=上(ゲームの長さ。袋の画像は動かない)。再生中に変えてもすぐ反映")]
    public Vector2 bagHitOffset = Vector2.zero;
    [Tooltip("袋持ち上げターンで、当たり判定の袋を見た目の袋に合わせて動かす(持ち手が伸びた分だけふちを上へ伸ばし、破れて戻ったら一緒に上へ)。横のふくらみには合わせない")]
    public bool bagHitFollowLook = true;
    [Tooltip("当たり判定の袋(左右のふち・底 = 商品が入る範囲)を見せる。袋の画像・3Dモデルがあっても重ねて出すので、画像と範囲を合わせるときに使う。OFF なら透明(当たり判定はそのまま)。再生中に変えてもすぐ反映")]
    public bool bagFrameVisible = false;
    [Tooltip("当たり判定の袋(左右のふち・底)を見せるときの色と透明度")]
    public Color bagFrameColor = new Color(1f, 0.2f, 0.2f, 0.6f);
    [Tooltip("袋に入ったときに出る金額の表示時間(秒)")]
    public float pricePopupTime = 1f;
    [Tooltip("袋の外で止まってから消えるまでの秒数(袋のふちや他の商品の上に乗ったとき)")]
    public float removeAfterStopTime = 0.5f;
    [HideInInspector] public int[] productPrices = { 100, 150, 200, 250, 300, 500 };

    [Header("レジ袋の画像(奥 → 袋の中の商品 → 手前 の3枚)")]
    [Tooltip("袋の画像(一番奥。色の濃い袋がおすすめ。未設定なら白いU字)。画像は袋の幅・高さに引き伸ばして表示し、商品がぶつかるふちは見えない壁になる")]
    public Sprite bagSprite;
    [Tooltip("奥の袋の画像の大きさ。X=横・Y=縦(1 で袋の幅・高さぴったり。底はそろえたまま。当たり判定は変わらない)。再生中に変えてもすぐ反映")]
    public Vector2 bagSpriteScale = Vector2.one;
    [Tooltip("奥の袋の画像の位置のずらし。X=右・Y=上(画像だけ動く。当たり判定は動かない)。再生中に変えてもすぐ反映")]
    public Vector2 bagSpriteOffset = Vector2.zero;
    [Tooltip("手前の袋の画像(一番手前。色の薄い袋)。袋の中の商品より手前に重ねる(奥の画像 → 商品 → この画像の3枚)。空なら出さない")]
    public Sprite bagFrontSprite;
    [Tooltip("ふちの絵(袋の中の商品より手前・Bag Front Sprite より奥に出す。空なら出さない)。大きさ・ずらしは Bag Front Scale / Bag Front Offset と同じ")]
    public Sprite bagOutlineSprite;
    [Tooltip("手前の袋の画像の色と透明度(A を下げるほど、中の商品がよく見える)")]
    public Color bagFrontColor = new Color(1f, 1f, 1f, 0.6f);
    [Tooltip("手前の袋の絵を「乗算」で重ねる(奥の袋の絵と袋の中の商品の色に、手前の絵の色を掛ける。白い所は変わらず、しわの灰色が影として乗る)。A で掛ける強さを弱められる。再生中に変えてもすぐ反映")]
    public bool bagFrontMultiply = false;
    [Tooltip("乗算の濃さ(白からの暗さを何倍にするか。1 で絵のまま・3 で3倍濃い影)。白っぽい絵で、しわが薄いときに上げる。再生中に変えてもすぐ反映")]
    public float bagFrontMultiplyStrength = 3f;
    [Tooltip("手前の袋の画像の大きさ。X=横・Y=縦(1 で袋の幅・高さぴったり。底はそろえたまま。当たり判定は変わらない)。再生中に変えてもすぐ反映")]
    public Vector2 bagFrontScale = Vector2.one;
    [Tooltip("手前の袋の画像の位置のずらし。X=右・Y=上(画像だけ動く。当たり判定は動かない)。再生中に変えてもすぐ反映")]
    public Vector2 bagFrontOffset = Vector2.zero;

    [Header("献立ミッション(献立の食材が全部袋に入ったら、それ以降の商品が倍)")]
    [Tooltip("献立と食材(食材は商品の一覧の名前と同じにする)。1試合に、この中から1つだけ出る")]
    public MenuRecipe[] menus = MenuRecipe.Defaults();   // 2026-12-18: 海鮮丼の食材を変えたので、シーンに保存された前の一覧を使わないように、名前を menuList から変えた
    [Tooltip("献立に必要な食材の数。Menus の食材の上から、この数だけ使う(0 なら全部)。どれを使うかは Menus の並び順で決まる")]
    public int menuIngredientCount = 3;
    [Tooltip("ON: 献立のマークを、棚の献立の食材の左上と、袋の画面の献立のメモ用紙の左上にいつも出す(どれが献立の食材か分かるように)")]
    public bool menuBadge = true;
    [Tooltip("献立のマークの絵。空ならスクリプトで描いたマーク(オレンジの丸にお茶わんとおはし)")]
    public Sprite menuBadgeSprite;
    [Tooltip("棚の商品に付けるマークの大きさ(ゲームの長さ)")]
    public float menuBadgeSize = 0.6f;
    [Tooltip("棚の商品に付けるマークの位置のずらし(商品の形のいちばん左上の点から。X 右・Y 上)")]
    public Vector2 menuBadgeOffset = new Vector2(0.05f, -0.05f);
    [Tooltip("ON: 棚で献立の食材に手をかざしている・持っている間は、袋の画面の下の帯のその食材を、シルエットではなく商品の見た目で出す")]
    public bool menuHoverShowLook = true;
    [Tooltip("ON: 献立の食材が袋に入った瞬間、袋の画面の下の帯のその食材のアイコンにキラキラを出す")]
    public bool menuSparkle = true;
    [Tooltip("キラキラの色")]
    public Color menuSparkleColor = new Color(1f, 0.95f, 0.55f, 1f);
    [Tooltip("キラキラの長さ(秒)")]
    public float menuSparkleTime = 0.9f;
    [Tooltip("キラキラの星の数")]
    public int menuSparkleCount = 10;
    [Tooltip("ON: この試合の献立の食材は、棚で傾けずにまっすぐ立てて置く(Shelf Messy が ON でも)")]
    public bool menuIngredientUpright = true;
    [Tooltip("メモ用紙に付けるマークの大きさ(メモ用紙の高さの何倍か)")]
    public float menuBadgeMemoSize = 0.32f;
    [Tooltip("この試合の献立を決める(Menus の番号。0始まり)。-1 ならランダム")]
    public int menuFixedIndex = -1;
    [Tooltip("袋の画面の献立を、下の帯(プレイヤーの色)・食材のアイコン・メモ用紙で出す。OFF なら前の文字だけの表示(Menu Label Position / Size)")]
    public bool menuPanelLayout = true;
    [Tooltip("下の帯の高さ(画面の高さの割合)")]
    [Range(0.02f, 0.5f)] public float menuBandHeight = 0.11f;
    [Tooltip("ON: 1P はメモ用紙が左・アイコンが右(2P は逆)。OFF で入れ替え")]
    public bool menuMemoLeftForP1 = true;
    [Tooltip("メモ用紙の画像(空なら白い四角)")]
    public Sprite menuMemoSprite;
    [Tooltip("(Menu Panel Layout が OFF のとき)袋の画面の献立の表示の場所(画面の真ん中が 0、右の端が 0.5、上の端が 0.5)。文字の左上の位置")]
    public Vector2 menuLabelPosition = new Vector2(-0.45f, 0.3f);
    [Tooltip("(Menu Panel Layout が OFF のとき)袋の画面の献立の文字の大きさ(1で普通)")]
    public float menuLabelSize = 1f;
    [Tooltip("まだ棚に出ていない献立の食材を、山札から引くときに優先する確率(0.25なら4回に1回)。残り時間が少なくなったら必ず出す")]
    [Range(0f, 1f)] public float menuIngredientBoost = 0.25f;
    [Tooltip("献立の食材を、1つにつき試合のあいだに何回棚に出すか(間をあけて出す。ふつうの引き方では出さない)。0 なら前のやり方(Menu Ingredient Boost)")]
    public int menuIngredientTimes = 2;
    [Tooltip("献立の食材の1回目を出し始める、試合の進み具合(0 = 始め、1 = 終わり)")]
    [Range(0f, 1f)] public float menuIngredientFrom = 0.05f;
    [Tooltip("献立の食材の1回目を出し終わる、試合の進み具合。1回目は From 〜 ここまでの序盤に、間をあけて出す")]
    [Range(0f, 1f)] public float menuIngredientFirstTo = 0.3f;
    [Tooltip("献立の食材の2回目からを出し終わる、試合の進み具合。2回目からは First To 〜 ここまでの間に、ばらばらの時刻で出す")]
    [Range(0f, 1f)] public float menuIngredientTo = 0.85f;
    [Tooltip("献立の食材は、高額ラッシュが始まる、この分(試合の進み具合。0.05 なら試合の 5%)前までに全部出し終える。Menu Ingredient To より早ければこちらを使う")]
    [Range(0f, 0.5f)] public float menuIngredientRushMargin = 0.05f;
    [Tooltip("完成したあとに袋に入れた商品の金額の倍率")]
    public float menuBonusRate = 1.2f;
    [Tooltip("「○○完成！」を出しておく秒数")]
    public float menuCompleteTime = 2.5f;
    [Tooltip("献立がそろったら、袋の画面のメモ用紙を「○○完成！」・料理の絵・「これから入れる商品の 金額UP！」に変える(食材の一覧は出さない)。OFF なら前のまま(食材の一覧の上に「完成！1.2倍」)")]
    public bool menuMemoDishDone = true;
    [Tooltip("献立がそろったときに「料理ができあがる」演出を出す(食材のアイコンが真ん中に集まってボフン → 料理の3Dモデルが出る。モデルは Assets/Resources/Dishes/)。OFF なら前の文字だけ")]
    public bool menuDishFx = true;
    [Tooltip("料理ができあがる演出で、料理が出てから消えるまでの秒数")]
    public float menuDishFxTime = 2.2f;
    [Tooltip("最後の食材が帯にはまったときのキラキラが終わってから、料理ができあがる演出を始めるまでの、さらに待つ秒数(一拍)")]
    public float menuDishFxPause = 0.25f;
    [Tooltip("料理の大きさ(画面の横はばに対する割合)")]
    [Range(0.1f, 1f)] public float menuDishFxSize = 0.6f;
    [Tooltip("料理を手前にかたむける角度(度)。0 だとお皿が真横から見える。向きがおかしいときは Menu Dish Fx Model Rotation で直す")]
    public float menuDishFxTilt = 35f;
    [Tooltip("料理のモデルにさらに足す回転(度。モデルの向きがおかしいとき用)")]
    public Vector3 menuDishFxModelRotation = Vector3.zero;
    [Tooltip("料理が回る速さ(度/秒)")]
    public float menuDishFxSpinSpeed = 60f;
    [Tooltip("演出の間、画面を暗くする濃さ(0 で暗くしない)")]
    [Range(0f, 1f)] public float menuDishFxDark = 0.6f;

    [Header("掴み合い(2人が同じ商品を掴んだとき)")]
    [Tooltip("1人が掴んでからこの秒数以内に、もう1人が同じ場所でAを押すと掴み合いになる。0なら掴み合いなし")]
    public float grabWindow = 0.5f;
    [Tooltip("連打: Aボタンを連打して、先に決まった回数押した方が勝ち / タイミング: 往復するゲージを最大に近いところで止めた方が勝ち(前の方式)")]
    public ClashMode clashMode = ClashMode.Mash;
    [Tooltip("連打のとき、先にこの回数Aを押した方が勝ち")]
    public int clashMashCount = 10;
    [Tooltip("ゲージが 0→最大→0 と往復する速さ(1秒あたりの往復回数。タイミングのとき)")]
    public float clashGaugeSpeed = 1.2f;
    [Tooltip("ゲージがこれ以上で止めたら「パーフェクト!」(1が最大。タイミングのとき)")]
    [Range(0f, 1f)] public float clashPerfect = 0.95f;
    [Tooltip("勝ち負けを表示しておく秒数")]
    public float clashResultTime = 1.2f;
    [Tooltip("掴み合いが決着したとき、1P/2Pの画面に「勝ち」「負け」を出しておく秒数")]
    public float clashWinLoseTime = 2f;
    [Tooltip("真ん中にしないときのゲージの高さ(横の棚の画面。中心が0、下の端が-5。縦のときは画面の下)")]
    public float clashGaugeY = -3.6f;

    [Header("キック(Xで蹴る)")]
    [Tooltip("蹴る強さ。袋の揺れ・跳ね・画面の揺れを全部まとめて何倍にするか(1 で今まで・2 で2倍・0.5 で半分)。細かく変えるときは下の Kick Shake Max などを使う。再生中に変えてもすぐ反映")]
    public float kickStrength = 1f;
    [Tooltip("キックのゲージが 0→最大→0 と往復する速さ(1秒あたりの往復回数)")]
    public float kickGaugeSpeed = 1.2f;
    [Tooltip("ゲージが出てから動き始めるまで、画面の真ん中に「蹴れ！！」を出す秒数(0 ですぐ動く)")]
    public float kickIntroTime = 1.5f;
    [Tooltip("ゲージが動き始める前に出す文字")]
    public string kickIntroText = "蹴れ！！";
    [Tooltip("ゲージがこれ以上で止めたら「パーフェクト!」(1が最大)")]
    [Range(0f, 1f)] public float kickPerfect = 0.95f;
    [Tooltip("1回蹴ってから、次に蹴れるまでの秒数(キックのため Kick Charge が OFF のときだけ)")]
    public float kickCooldown = 3f;
    [Tooltip("キックのため: 袋に何個入れたら満タン(蹴れる)か")]
    public int kickChargeItems = 5;
    [Tooltip("ON: キックのゲージを画像の丸いマーク(Assets/Resources/KickUI/ の KickUI_0・KickUI_100)で出す。下から水面のようにたまり、満タンで光る / OFF: 今までの足のマークとキックランプ")]
    public bool kickUiImages = true;
    [Tooltip("たまっていないときの絵。空なら Assets/Resources/KickUI/KickUI_0")]
    public Sprite kickUiEmpty;
    [Tooltip("満タンのときの絵(たまった所にもこの絵を出す)。空なら Assets/Resources/KickUI/KickUI_100")]
    public Sprite kickUiFull;
    [Tooltip("丸いキックのマークの直径(ゲームの長さ)。位置は Kick Icon Offset でずらせる")]
    public float kickUiSize = 1.8f;
    [Tooltip("たまるときの速さ(1秒でゲージの何本分上がるか。1 で 1秒で空→満タン)")]
    public float kickUiFillSpeed = 0.8f;
    [Tooltip("たまり始めの、たまった所の明るさ(1 = 満タンと同じ・小さいほど暗い)。たまるほど満タンの明るさに近づく")]
    [Range(0f, 1f)] public float kickUiFillBrightness = 0.7f;
    [Tooltip("満タンの間、後ろで光る明るさ(0 で光らない)")]
    [Range(0f, 1f)] public float kickUiGlow = 0.8f;
    [Tooltip("左上の足のマーク(ゲージ)の絵。空なら自動生成の足。足が上・つま先が下の、縦長の絵を想定")]
    public Sprite kickIconSprite;
    [Tooltip("足のマークの縦の長さ(ゲームの長さ)")]
    public float kickIconSize = 1.6f;
    [Tooltip("足のマークの位置のずれ(画面の左上から。X 右・Y 上)")]
    public Vector2 kickIconOffset = Vector2.zero;
    [Tooltip("足のマークの、たまっていない所の色(半透明)")]
    public Color kickIconEmptyColor = new Color(0.6f, 0.6f, 0.6f, 0.35f);
    [Tooltip("足のマークの、たまった所の色の段階(左 = 足の下 → 右 = 足の上)。初めは 寒色(青) → 緑 → 黄 → オレンジ → 暖色(赤)。再生中に変えてもすぐ反映")]
    public Gradient kickIconGradient = DefaultKickGradient();
    [Tooltip("ON: 足のマークのたまった所を1色(Kick Icon Fill Color)で塗る / OFF: 色の段階(Kick Icon Gradient)。再生中に変えてもすぐ反映")]
    public bool kickIconSingleColor = true;
    [Tooltip("ON: 2P の足のマーク(キックのゲージ)とキックランプを、画面の右上に出す(1P は左上)")]
    public bool kickIconRightFor2P = true;
    [Tooltip("ON: キックのゲージが満タンになったら、左上に目立つキックランプ(光るランプ・回る光の線・点滅)を出す。音も鳴る")]
    public bool kickLamp = true;
    [Tooltip("ON: キックランプを点滅させる / OFF: ずっと明るく光ったまま")]
    public bool kickLampBlink = false;
    [Tooltip("キックランプの色")]
    public Color kickLampColor = new Color(1f, 0.2f, 0.35f, 1f);
    [Tooltip("キックランプの大きさ(直径。ゲームの長さ)")]
    public float kickLampSize = 2.2f;
    [Tooltip("キックランプの位置のずれ(左上から。X 右・Y 上)")]
    public Vector2 kickLampOffset = Vector2.zero;
    [Tooltip("キックランプの中の文字")]
    public string kickLampText = "KICK!";
    [Tooltip("キックランプの下に出す、操作の文字")]
    public string kickLampHint = "Xでキック";
    [Tooltip("光ったときに音を鳴らす")]
    public bool kickLampSound = true;
    [Range(0f, 1f)] public float kickLampVolume = 0.6f;
    [Tooltip("足のマークの、たまった所の色(Kick Icon Single Color が ON のとき)。再生中に変えてもすぐ反映")]
    public Color kickIconFillColor = new Color(1f, 0.55f, 0.1f, 1f);
    [Tooltip("足のマークの縁取りの色")]
    public Color kickIconOutlineColor = new Color(0.15f, 0.15f, 0.15f, 0.9f);
    [Tooltip("足のマークの縁取りの太さ(足の縦の長さの割合。0 なら縁取りなし)")]
    [Range(0f, 0.2f)] public float kickIconOutlineWidth = 0.05f;
    [Tooltip("足が棚の画面を飛んでいく秒数")]
    public float kickFlightTime = 0.7f;
    [Tooltip("足の見え方の確認: ON にすると、棚の画面の左に 1P 用・右に 2P 用の足を止めて出す(飛ぶときと同じ向き)。下の足の欄を再生中に変えるとすぐ反映。決まったら OFF に戻す")]
    public bool kickFootPreview = false;
    [Tooltip("足の3Dモデル(プレハブか FBX)。入れると画像の代わりに出る。未設定なら Kick Foot Sprite → 自動生成の靴")]
    public GameObject kickFootModel;
    [Tooltip("足の3Dモデルの向き(度。X/Y/Z)。Kick Foot Preview を見ながら「つま先が右・足の裏が下」になるように回す")]
    public Vector3 kickFootModelRotation = Vector3.zero;
    [Tooltip("足の3Dモデルの位置のずれ(足の大きさを1として。X 右・Y 上。飛ぶ向きに回す前の向きで)")]
    public Vector2 kickFootModelOffset = Vector2.zero;
    [Tooltip("足の3Dモデルが飛ぶ間に再生するモーション(FBX の ▶ を開いた中のクリップ。空なら動かさない)")]
    public AnimationClip kickFootClip;
    [Tooltip("足のモーションの速さ(1 でそのまま・2 で2倍速)。Kick Foot Clip Fit が ON のときは使わない")]
    public float kickFootClipSpeed = 1f;
    [Tooltip("足を伸ばす動き: ON なら、置き場所(Kick Foot Rest Position。Kick Foot Preview で見える場所)から相手の側へ足を伸ばして(モーションしながら)、届いたら置き場所へ引っ込める。OFF なら画面を横切って飛ぶ")]
    public bool kickFootExtend = true;
    [Tooltip("足を伸ばす動き: 足を伸ばし切るまでの秒数")]
    public float kickExtendTime = 0.35f;
    [Tooltip("足の置き場所(Kick Foot Preview で見える場所・伸ばす動きの出発点)。X = 画面の真ん中から自分の側へ(画面の幅の割合。1P は左・2P は右)・Y = 上へ(画面の高さの割合)。再生中に変えると、Preview もすぐ動く")]
    public Vector2 kickFootRestPosition = new Vector2(0.5f, 0f);   // 2026-11-20 プログラマー: 足は全体が見えなくていい(袋が蹴られたと分かればいい)。画面の外寄りに置く
    [Tooltip("足を伸ばす動き: 置き場所から、相手の側(1P は右・2P は左)へ横にどれだけ伸ばすか(ゲームの長さ。足が画面の真ん中(相手の側との境目)に届くくらいにする)")]
    public float kickFootReachDistance = 2.5f;
    [Tooltip("足を伸ばす動き: 足の先が、相手の側の画面のふち(1P は右・2P は左の枠)にちょうど届くまで伸ばす(長さは足の大きさから自動。Kick Foot Reach Distance は使わない)")]
    public bool kickFootReachToEdge = true;   // 2026-11-20 プログラマー: 足は画面の外寄りから出し、足先が袋のふちにちょうど当たるようにする
    [Tooltip("足を伸ばす動き: 棚の画面には出さず、蹴られた人の画面(袋の画面)に出して、相手の袋を蹴る(1P のキックは 2P の画面の左から・2P のキックは 1P の画面の右から)。置き場所 Kick Foot Rest Position もその画面の中になる。OFF なら棚の画面に出す")]
    public bool kickOnBagScreen = true;
    [Tooltip("手前から奥へ蹴る(Kick Foot Extend に関係なく使う): 蹴られた人の画面の下の、蹴った人の側の角(2P のキックは 1P の画面の右下・1P のキックは 2P の画面の左下)に足が出て、袋へ向かって斜めに伸ばし、奥へ行くほど少し小さくする。右の角から出るときは左右反転。足の向きは Kick Foot Preview を見ながら Kick Foot Model Rotation(と Kick Foot Front Rotation)で合わせる。OFF なら Kick Foot Extend の動き")]
    public bool kickFootFromFront = true;
    [Tooltip("手前から蹴る: 足の全体の向き(度。X/Y/Z)。足先が奥(画面の向こう)を向くように回す")]
    public Vector3 kickFootFrontRotation = Vector3.zero;
    [Tooltip("手前から蹴る: 足の置き場所(角)。X = 画面の真ん中から蹴った人の側へ・Y = 画面の下のふちから上へ(どちらも画面の大きさの割合。X 0.5 で画面の横のふち・Y マイナスで画面の下の外)")]
    public Vector2 kickFrontCornerPosition = new Vector2(0.4f, 0.05f);
    [Tooltip("手前から蹴る: 1P の画面に出る足(2P のキック)の位置の微調整(ゲームの長さ。X 右・Y 上)。出る場所も届く場所も一緒にずれる。再生中に変えると Preview もすぐ動く")]
    public Vector2 kickFootOffsetOnP1Screen = Vector2.zero;
    [Tooltip("手前から蹴る: 2P の画面に出る足(1P のキック)の位置の微調整(ゲームの長さ。X 右・Y 上)。出る場所も届く場所も一緒にずれる。再生中に変えると Preview もすぐ動く")]
    public Vector2 kickFootOffsetOnP2Screen = Vector2.zero;   // 2026-11-24 プログラマー: 2P のキックは 1P の画面の右下・1P のキックは 2P の画面の左下に出す
    [Tooltip("手前から蹴る: 足の真ん中(Kick Foot Model Offset で合わせた点)を、袋のどの高さまで上げるか(0 = 袋の底 〜 1 = 袋の上)")]
    [Range(0f, 1f)] public float kickFrontHitHeight = 0.35f;
    [Tooltip("手前から蹴る: 蹴り終わり(奥)での足の大きさ(1 で変わらない・0.8 で 8割)。小さくすると、奥へ蹴り込んだように見える")]
    public float kickFrontDepthScale = 0.8f;
    [Tooltip("足を伸ばす動き: 伸ばし切ってから止まっている秒数")]
    public float kickExtendHold = 0.2f;
    [Tooltip("足を伸ばす動き: 引っ込める秒数")]
    public float kickRetractTime = 0.3f;
    [Tooltip("足を伸ばす動き: モーション(Kick Foot Clip)を、伸ばし切ったときにちょうど終わる速さで再生する")]
    public bool kickFootClipFit = true;
    [Tooltip("足の画像(3Dモデルも画像も未設定なら自動生成の靴)。つま先が右を向いた画像を想定")]
    public Sprite kickFootSprite;
    [Tooltip("足の大きさ(縦横の長いほうがこの長さになる。3Dモデル・画像どちらにも効く)")]
    public float kickFootSize = 2.5f;
    [Tooltip("足の全体の向きの調整(度)。つま先が飛ぶ方向を向かないときに変える(3Dモデル・画像どちらにも効く)")]
    public float kickFootRotation = 0f;
    [Tooltip("威力が最大のときの、相手のレジ袋の左右の揺れ幅")]
    public float kickShakeMax = 3f;
    [Tooltip("威力が最大のときの、相手のレジ袋が上に跳ねる高さ(中の商品が浮く)")]
    public float kickShakeUp = 0.3f;
    [Tooltip("1秒に揺れる回数")]
    public float kickShakeFrequency = 4f;
    [Tooltip("同じ机なので、蹴った人のレジ袋も揺れる。相手の揺れに対する割合(0.3なら3割。0なら揺れない)")]
    [Range(0f, 1f)] public float kickSelfShake = 0.3f;
    [Tooltip("足が届いたときに、1P/2Pの画面(カメラ)がずれる大きさ(威力が最大のとき)。0なら画面は揺れない。棚の画面は揺れない")]
    public float kickScreenShake = 0.6f;
    [Tooltip("画面が揺れる秒数")]
    public float kickScreenShakeTime = 0.5f;
    [Tooltip("相手のレジ袋が揺れる秒数")]
    public float kickShakeTime = 1f;

    [Header("タイムアップ: 袋を持ち上げる(機能のON/OFF の Bag Lift On Time Up)・カメラ")]
    [Tooltip("タイムアップしてから持ち上げ始めるまでの秒数(落ちている途中の商品が袋に入るのを待つ)")]
    public float bagLiftDelay = 0.8f;
    [Tooltip("持ち上げる高さ(1P/2Pの画面の高さを1として。0.2なら2割)。袋の上の合計金額が画面からはみ出さない高さまでで止まる")]
    [Range(0f, 0.6f)] public float bagLiftRatio = 0.2f;
    [Tooltip("持ち上げるのにかかる秒数(小さいほど速く持ち上がり、商品がこぼれやすい)")]
    public float bagLiftTime = 1.5f;
    [Tooltip("「袋持ち上げターン！」を出してから、持ち上げ始めるまでの秒数")]
    public float bagLiftAnnounceTime = 1.5f;
    [Tooltip("持ち上げたまま耐える秒数(「耐えろ！ あと3」と数える)。耐えたら合計金額の結果発表へ")]
    public float bagLiftHoldTime = 3f;
    [Tooltip("ON: 高く積みすぎた袋は、持ち上げている間 左右にプルプル震える(中の商品もゆれて、こぼれることがある)")]
    public bool liftWobble = true;
    [Tooltip("震え始める高さ: 袋の口(当たり判定の袋の上のはし)より、これだけ上まで積んだら(ゲームの長さ)")]
    public float liftWobbleFrom = 0.5f;
    [Tooltip("震えの幅: それより上に積んだ高さ 1 あたり(ゲームの長さ)。高く積むほど大きく震える")]
    public float liftWobbleAmount = 0.06f;
    [Tooltip("震えの幅の最大(ゲームの長さ)")]
    public float liftWobbleMax = 0.25f;
    [Tooltip("震える速さ(1秒に何往復)")]
    public float liftWobbleSpeed = 9f;
    [Tooltip("袋持ち上げターンから、1P/2P の画面のカメラを持ち上げた袋(持ち手)と一緒に上へ動かす(机が映りすぎないように。結果発表のあいだも上がったまま)")]
    public bool bagLiftCameraFollow = true;
    [Tooltip("袋持ち上げターンから、1P/2P の画面のカメラを引いて広く映す倍率(1 なら引かない。1.5 なら 1.5 倍の範囲)。Auto Fit Player Screens が ON のときだけ")]
    public float bagLiftCameraZoom = 1.5f;

    [Header("袋が破れる・きしむ(機能のON/OFF の Bag Tear Enabled / Bag Creak Enabled)")]
    [Tooltip("袋の中の商品の重さの合計がこれを超えていたら、持ち上げたときに破れる(重さ 1 の商品が何個ぶんか)。重さは画面には出さない")]
    public float bagMaxWeight = 15f;
    [Tooltip("上まで持ち上げてから、破れるまでの秒数(耐えている途中で破れる。Bag Lift Hold Time より長くすると、耐える時間の最後に破れる)")]
    public float bagTearDelay = 2f;
    [Tooltip("破れたとき、袋の底から出た中身が左右へ流れる強さ(速さはばらばら。速いものは画面の外へ流れて消え、遅いものは机に残る。0ならまっすぐ下へ落ちる)")]
    public float bagTearScatter = 1.5f;
    [Tooltip("擬音が出はじめる重さ(破れる重さ Bag Max Weight を1として。0.7なら7割)")]
    [Range(0f, 0.99f)] public float bagCreakStart = 0.7f;
    [Tooltip("出す擬音(この中からランダム)")]
    public string[] bagCreakWords = { "ミシ…", "ミシミシ…", "ギシ…", "ギチ…" };
    [Tooltip("擬音の文字の大きさ(1で普通)")]
    public float bagCreakSize = 1f;
    [Tooltip("ON: 持ち上げたときに破れるかを、擬音の色(重さ)ごとの確率で決める(白 Bag Tear Chance White・黄色 Bag Tear Chance Yellow・赤 = 破れる重さを超えた 100%)。" +
             "とがった商品(Bag Sharp Products)が入っていると、1つにつき Bag Sharp Tear Bonus だけ破れやすい。OFF: 前のように Bag Max Weight を超えたら必ず破れる")]
    public bool bagTearByChance = true;
    [Tooltip("擬音が黄色になるところ(擬音の出はじめ〜破れる重さ を 0〜1 として。0.5 なら真ん中から黄色。それより軽いと白)")]
    [Range(0f, 1f)] public float bagCreakYellowFrom = 0.5f;
    [Tooltip("擬音が白いときに、持ち上げて破れる確率(0.05 = 5%)")]
    [Range(0f, 1f)] public float bagTearChanceWhite = 0.05f;
    [Tooltip("擬音が黄色のときに、持ち上げて破れる確率。X = 黄色になったところ・Y = 破れる重さの直前(重いほど Y に近づく。0.2〜0.3 = 20〜30%)")]
    public Vector2 bagTearChanceYellow = new Vector2(0.2f, 0.3f);
    [Tooltip("とがった商品(袋が破れやすくなる)。商品の一覧の名前")]
    public string[] bagSharpProducts = { "ずわいかに", "いせえび", "ゆでえび", "てばさき", "さんま", "いわし" };
    [Tooltip("とがった商品1つにつき、破れる確率に足す値(0.1 = +10%。擬音が出ていない軽い袋でも足す)")]
    [Range(0f, 1f)] public float bagSharpTearBonus = 0.1f;

    [Header("袋が破れる演出(伸びる・底が開く・ゴムパッチン)")]
    [Tooltip("中の重さが破れる重さのこの割合を超えたら伸び始める(1 で破れる重さのとき一番伸びる)")]
    [Range(0f, 1f)] public float bagStretchStart = 0.6f;
    [Tooltip("モデルが無いとき: 一番伸びたとき、持ち手のほうが上へ伸びる長さ(袋の高さの何倍か)。底は動かない")]
    public float bagStretchAmount = 0.4f;
    [Tooltip("モデルが無いとき: 一番伸びたとき、持ち手のほうが細くなる割合(0.4 なら幅が6割に)")]
    [Range(0f, 1f)] public float bagHandleThin = 0.4f;
    [Tooltip("モデルが無いとき: 一番伸びたとき、下のほうが横にふくらむ割合(0.25 なら幅が1.25倍に)")]
    public float bagBottomBulge = 0.25f;
    [Tooltip("モデルが無いとき: 一番伸びたとき、底の角が持ち上がって底が丸くなる大きさ(袋の高さの何倍か)")]
    public float bagBottomRound = 0.12f;
    [Tooltip("破れる直前(上まで持ち上げたあと)に袋が震える大きさ(0なら震えない)")]
    public float bagTearShake = 0.04f;
    [Tooltip("破れたとき、底の当たり判定(左右2枚の扉)が下へ開く角度(度)。見た目は穴が開く形")]
    [Range(10f, 180f)] public float bagBottomOpenAngle = 75f;
    [Tooltip("底が開ききるまでの秒数")]
    public float bagBottomOpenTime = 0.5f;
    [Tooltip("モデルが無いとき: 破れて底に開く穴の高さ(袋の高さの割合)")]
    [Range(0.05f, 1f)] public float bagBottomFlapHeight = 0.3f;
    [Tooltip("モデルが無いとき: 穴の左右に残る、脚のようなふちの幅(袋の幅の割合)")]
    [Range(0.02f, 0.4f)] public float bagLegWidth = 0.1f;
    [Tooltip("モデルが無いとき: 脚が下へ垂れる長さ(袋の高さの割合)")]
    public float bagLegDrop = 0.1f;
    [Tooltip("破れた瞬間、伸びていた分だけ袋の下のほうが、ゴムパッチンのように持ち手のほうへパチンと戻る(元の長さ・形に戻る。持ち手は動かない。中身はそのまま下へ落ちる)。戻る長さは伸びの大きさ(Bag Stretch Amount)で決まる")]
    public bool bagSnapBack = true;
    [Tooltip("戻って揺れが止まるまでの秒数")]
    public float bagSnapTime = 0.9f;
    [Tooltip("止まるまでに上下にびよんびよんする回数(戻りすぎて縮む揺れ)")]
    public float bagSnapBounces = 3f;
    [Tooltip("破れたとき飛ぶビニールの破片の数(0なら出さない)")]
    public int bagTearPieces = 10;
    [Tooltip("ビニールの破片の色")]
    public Color bagTearPieceColor = new Color(1f, 1f, 1f, 0.85f);

    [Header("レジ袋の3Dモデル(まだ使っていない。入れると袋の画像の代わりに出る)")]
    [Tooltip("レジ袋の3Dモデル(プレハブ)。入れると袋の絵の代わりに、袋の幅・高さぴったりに引き伸ばして出す(当たり判定は今までどおり)。中の商品を見せるには、半透明のマテリアルにするか手前の面を無くしておく")]
    public GameObject bagModel;
    [Tooltip("袋の3Dモデルの向き(度)。プレハブの向きの上に足す")]
    public Vector3 bagModelRotation = Vector3.zero;
    [Tooltip("袋の3Dモデルの大きさ。X=横・Y=縦・Z=奥行き(全部1なら袋の幅・高さぴったり)")]
    public Vector3 bagModelScale = Vector3.one;
    [Tooltip("袋の3Dモデルの位置のずらし")]
    public Vector3 bagModelOffset = Vector3.zero;
    [Tooltip("持ち上げたとき重さで伸びる、モデルのシェイプキーの名前(Blender で付けた名前。英語がおすすめ)")]
    public string bagStretchShape = "Stretch";
    [Tooltip("袋の3Dモデルの、底が真ん中から左右に開いた形のシェイプキーの名前(破れたら 0→100 にする)")]
    public string bagOpenShape = "Open";
    [Tooltip("袋が裂けるアニメーション(FBX の中のアニメーション)。破れる時間の Bag Tear Open Time 秒前から再生する")]
    public AnimationClip bagTearClip;
    [Tooltip("裂けるアニメーションを始めてから、穴が開いて中身が落ちるまでの秒数(アニメーションで穴が開くところに合わせる)")]
    public float bagTearOpenTime = 0.4f;

    // 自動で計算する値など(Inspector には出ない)
    float BagFloorY => floorY + bagPositionOffset.y;  // 袋の底の高さ(机の高さ + 袋の位置のずらし)
    // 当たり判定の袋(商品が入る範囲)。見た目の袋(bagX・BagFloorY・bagWidth・bagHeight)に、当たり判定だけのずらし・足し引きをする
    float BagHitX => bagX + bagHitOffset.x;
    float BagHitFloorY => BagFloorY + bagHitOffset.y;
    float BagHitWidth => Mathf.Max(0.1f, bagWidth + bagHitSize.x);
    float BagHitHeight => Mathf.Max(0.1f, bagHeight + bagHitSize.y);
    float DeskOuterX => wallX * Mathf.Max(1f, deskExtend);   // 本当の机の端と見えない壁(画面の外まで続く)

    class Player
    {
        public string name;
        public int screen;
        public int layer;
        public Transform cursorShop;     // 棚画面のカーソル
        public Transform cursorOwn;      // 自分の画面のカーソル
        public Vector2 shopPos;
        public Vector2 ownPos;
        public Color color;
        public bool inShop = true;       // true: 棚を操作中 / false: 自分の画面を操作中
        public GameObject held;          // 掴んでいる商品(自分の画面で持ち運び中)
        public readonly List<GameObject> dropped = new List<GameObject>();   // 自分の画面に落とした商品(まだ袋に入っていない)
        public readonly List<GameObject> inBag = new List<GameObject>();     // 袋に入った商品
        public Bag bag;
        public int total;                // 袋に入った商品の合計金額
        public GameObject lastTaken;     // 最後に棚から取った商品(掴み合いの判定用)
        public float lastTakenTime;
        public Bounds lastTakenBounds;   // 取ったときの棚での範囲
        public Vector3 lastTakenShelfPos;
        public KickGauge kick;           // キックのゲージ中なら null 以外
        public Transform kickLampRoot;   // キックランプ(TwoPlayerShop2D.KickLamp.cs)
        public SpriteRenderer kickLampGlow, kickLampRays, kickLampBody;
        public TextMesh kickLampText, kickLampHint;
        public float kickLampTime = -1f; // 光ってからの秒数(消えているときは -1)
        public Vector3 kickIconCenter;   // 足のマークの真ん中(キックのチュートリアルで明るくする所)
        public float kickCooldown;       // 0より大きい間は蹴れない
        public TextMesh kickLabel;       // 自分の画面の「X: キック」表示
        public int kickChargeCount;      // キックのため: 袋に入れた商品の数(蹴ったら 0)
        public Transform kickIcon;       // 左上の足のマーク(ゲージ)
        public SpriteRenderer kickIconOutline, kickIconBack, kickIconFill;
        public Transform kickUiRoot;     // 画像のキックのマーク(TwoPlayerShop2D.KickUI.cs)
        public SpriteRenderer kickUiAura, kickUiBase, kickUiFill, kickUiShine, kickUiLine, kickUiFlash, kickUiRing, kickUiRing2;
        public SpriteMask kickUiMask;
        public TextMesh kickUiHint;
        public float kickUiLevel;        // 表示しているたまり具合(0〜1。本当の値へ、するする近づける)
        public float kickUiFullTime = -1f;
        public float kickUiOffTime = -1f;    // 満タンのゲージを使ってからの秒数(電球が消えるような光と輪を出す間。出していないときは -1)   // 満タンになってからの秒数(まだなら -1)
        public Coroutine shakeRoutine;   // 自分のレジ袋が揺れている処理
        public Coroutine screenShakeRoutine;   // 自分の画面(カメラ)が揺れている処理
        public string completedMenu;     // 完成した献立の名前(献立ミッション。まだなら null)
        public bool menuIconsUsed;       // 献立がそろって、帯の食材のアイコンが真ん中へ飛んでいき料理になった(帯のアイコンは消す。TwoPlayerShop2D.DishFx.cs)
        public bool memoDoneShown;       // 袋の画面のメモ用紙を「完成！」の形に変えたか(料理ができあがる演出で、料理がメモへ飛んでいって着いたら true。TwoPlayerShop2D.DishFx.cs)
        public float stackShift;         // 積み上げでカメラを上げた量(TwoPlayerShop2D.StackCamera.cs)
        public float stackTarget;        // 上げたい量(棚で商品を選んでいる間に決める)
        public SpriteRenderer stackLine; // カメラが上がり始める線(確かめる用)
        public bool hasCameraBase;
        public Vector3 cameraBase;       // 揺れていないときのカメラの位置
    }

    // 棚の1か所ぶん(どこに・どんな商品を置くか)
    class ShelfSlot
    {
        public Vector2 pos;
        public ProductShape shape;
        public Color color;
        public int count;   // これまでに置いた個数(名前の番号に使う)
        public int product = -1;   // 置く商品(商品の一覧の番号。ランダム補充のとき。-1 = 空き)
        public GameObject go;      // 今置いてある商品(無ければ null)
        public TextMesh tag;       // このマスの値札
        public TextMesh[] tagOutline;   // 値札のふち(同じ文字を黒で8方向に少しずらして、後ろに重ねる)
        public float tagTop;            // 値札の下のはしを置ける、いちばん上の高さ(上の段にかからないように)
        public GameObject blockedBy;
        public bool hasAlloc;           // 詰めて並べたときの場所がある(shelfPacked。TwoPlayerShop2D.ShelfPack.cs)
        public float allocX, allocW;    // その場所: 棚の左のはしからの、商品の真ん中の位置 / 使える幅
        public bool packedOut;          // 詰めたら入りきらなかったので、次に棚が回ってくるまで置かない    // 大きな商品がかかっているので、ここには置かない(その商品が無くなったら空く。TwoPlayerShop2D.Shelf.cs)
    }

    Player p1, p2;
    readonly List<ShelfSlot> slots = new List<ShelfSlot>();
    readonly Dictionary<GameObject, ShelfSlot> slotOf = new Dictionary<GameObject, ShelfSlot>();
    readonly Dictionary<GameObject, int> priceOf = new Dictionary<GameObject, int>();   // 商品ごとの金額
    static Font labelFont;
    static Sprite gaugeSprite;
    readonly Dictionary<Collider2D, GameObject> products = new Dictionary<Collider2D, GameObject>();
    readonly Dictionary<GameObject, Color> originalColors = new Dictionary<GameObject, Color>();
    static Sprite squareSprite, circleSprite, arrowSprite;
    string lastEvent = "";
    readonly List<Transform> floors = new List<Transform>();   // 1P/2P画面の床
    float appliedFloorY;   // 床に今反映している高さ
    float appliedWallX;    // 壁に今反映している位置
    float appliedDeskThickness;
    Vector2 appliedDeskHitSize, appliedDeskHitOffset;   // 机の当たり判定だけの足し引き・ずらし(今反映している値)
    int dropOrder = 0;   // 落とした順に手前へ重ねる
    Gamepad pad1, pad2;  // 参加済みのコントローラー(Aボタンで割り当て)

    // ---------- 初期化 ----------

    void Start()
    {
        // 1秒に描く回数の上限(Target Frame Rate)。上限が無いと、再生中ずっと PC が全力で描き続けて、熱・電気の使いすぎで落ちることがある
        if (targetFrameRate > 0) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = targetFrameRate; }
        ApplyTextFont();   // 文字のフォントと解像度(TwoPlayerShop2D.Bag.cs)。文字を作る前に決める
        if (switcher == null) switcher = FindAnyObjectByType<DisplayTestSwitcher>();
        if (switcher == null) { Debug.LogError("[Shop2D] DisplayTestSwitcher が見つかりません"); return; }
        ApplyMonitorMode();   // 縦型/横型の配置を、袋・机・商品・文字などの設定に入れる
        RestorePads();   // もう一度遊ぶとき、前のゲームのコントローラーの割り当てを戻す
        ChooseMenu();    // この試合の献立(TwoPlayerShop2D.Menu.cs)

        SetupPhysicsLayers();
        ApplyProductCsv();   // 商品のステータスを表(CSV)から読む(TwoPlayerShop2D.Csv.cs)。棚に並べる前に
        ApplyDebugMode();    // デバッグモード(TwoPlayerShop2D.Debug.cs)。棚に並べる前に
        CreateProducts();
        if (arrangeCameras) ArrangeCameras();

        p1 = CreatePlayer("1P", screenP1, layerP1, p1Color, p1CursorSprite, new Vector2(-4f, -3f));
        p2 = CreatePlayer("2P", screenP2, layerP2, p2Color, p2CursorSprite, new Vector2(4f, -3f));

        ApplyScreenAssignment();   // 1P/棚/2P をどのカメラに映すか(背景の色・映すもの)
        ApplyShopLayout();
        ApplyPlayerLayout();   // 床・袋・落とす高さを、1P/2Pの画面の範囲から計算する

        if (createFloor)
        {
            CreateFloor(layerP1);
            CreateFloor(layerP2);
        }

        if (createBag)
        {
            p1.bag = CreateBag(p1);
            p2.bag = CreateBag(p2);
            LayoutBags();
        }

        // 最初は両プレイヤーとも棚を操作中
        foreach (var p in new[] { p1, p2 })
        {
            p.cursorShop.gameObject.SetActive(true);
            p.cursorOwn.gameObject.SetActive(false);
        }
    }

    // 3つの画面は同じワールド座標を使っているので、
    // 画面(レイヤー)が違う物同士は物理的にぶつからないようにする
    void SetupPhysicsLayers()
    {
        Physics2D.IgnoreLayerCollision(layerP1, layerP2, true);
        Physics2D.IgnoreLayerCollision(layerP1, layerShop, true);
        Physics2D.IgnoreLayerCollision(layerP2, layerShop, true);
        // 同じ画面の中(1P同士、2P同士)はぶつかる
        Physics2D.IgnoreLayerCollision(layerP1, layerP1, false);
        Physics2D.IgnoreLayerCollision(layerP2, layerP2, false);
        // 積み重なった商品が、重さで袋のふちにめり込んだり、すり抜けたりしにくくなるように、物理の計算を丁寧にする
        Physics2D.velocityIterations = Mathf.Max(Physics2D.velocityIterations, 12);
        Physics2D.positionIterations = Mathf.Max(Physics2D.positionIterations, 8);
    }

    void CreateProducts()
    {
        int count = TotalSlotCount;   // 段 x 列 x 棚の数(TwoPlayerShop2D.Shelf.cs)
        if (UseDeck) InitDeck();   // 山札を作り直す(TwoPlayerShop2D.Deck.cs)
        for (int i = 0; i < count; i++)
        {
            // ランダム補充: 山札からランダムに引く / そうでなければ「商品の一覧」の i 番目(一覧が短ければ繰り返す)
            var slot = new ShelfSlot { pos = ShelfSlotPosition(i) };
            slots.Add(slot);
            if (UseDeck) slot.product = DrawCard();
            if (!UseDeck || slot.product >= 0) PlaceProduct(slot);
            // 詰めて並べる(TwoPlayerShop2D.ShelfPack.cs)。1画面ぶんの棚ごとに、並べ終わったらすぐ詰める
            // (入りきらなかった商品は山札に戻るので、次の棚で使える。全部引いてから詰めると、出せる商品が足りなくなる)
            if (shelfPacked && (i + 1) % ShelfCount == 0) PackSection(i / ShelfCount);
        }
    }

    // 棚の場所に商品を1個置く
    void PlaceProduct(ShelfSlot slot)
    {
        // 大きな商品がかかっているマス・詰めたら入りきらなかった場所には置かない(TwoPlayerShop2D.Shelf.cs / .ShelfPack.cs)
        if ((slot.blockedBy != null && slotOf.ContainsKey(slot.blockedBy)) || (shelfPacked && slot.packedOut))
        {
            if (UseDeck && slot.product >= 0) { ReturnCard(slot.product); slot.product = -1; }
            SetSlotTag(slot);
            return;
        }
        slot.blockedBy = null;
        slot.count++;
        var info = SlotInfo(slot);
        slot.shape = info.shape;
        slot.color = RankColor(info.rank);
        string objName = slot.count == 1 ? info.name : $"{info.name}_{slot.count}";
        // 3Dモデル → 画像 → 仮の図形 の順に、入っているものを使う
        var go = info.model != null ? MakeModelProduct(objName, slot.pos, info, layerShop)
                                    : MakeSprite(objName, slot.pos, slot.shape, slot.color, layerShop, info.sprite);
        // 商品ごとの大きさ。当たり判定も一緒に変わる(0 以下なら 1 のまま)
        //  - 3Dモデルの商品は Size を使わず、Model Size を使う(Size は画像・図形に合わせた値なので)
        float scale = info.model != null ? info.modelSize : info.size;
        if (scale > 0f) go.transform.localScale *= scale;
        if (debugMode && slot.count == 1) LogDebugSize(go, info);   // デバッグモード: 表の大きさと実際の大きさを Console に(TwoPlayerShop2D.Debug.cs)
        infoOf[go] = info;   // 割れるか・重さ(TwoPlayerShop2D.Fragile.cs)。棚に置く前に入れる(献立の食材はまっすぐ立てるため)
        PutOnShelf(go, slot);   // 棚を出すときは板の上に乗せる
        RegisterProduct(go);
        slotOf[go] = slot;
        slot.go = go;
        BlockAroundBigProduct(go, slot);   // 大きな商品なら、かかっているマスを空ける(TwoPlayerShop2D.Shelf.cs)
        if (UseDeck) MarkShown(slot.product);   // この試合で棚に出した(献立の食材を必ず出すため。TwoPlayerShop2D.Deck.cs)
        SetSlotTag(slot);   // 値札をこの商品に
        priceOf[go] = info.price;
    }

    System.Collections.IEnumerator RefillLater(ShelfSlot slot, GameObject taken)
    {
        yield return new WaitForSeconds(refillDelay);
        // 掴み合い中は、取り合っている商品が棚に戻っているので補充を待つ
        while (clash != null && clash.product == taken) yield return null;
        if (!slots.Contains(slot)) yield break;   // 待っている間に段・列が変わって、この場所が無くなった
        if (slot.go != null) yield break;         // 待っている間に、もう置かれた(棚が回ったとき)
        if (UseDeck)
        {
            slot.product = DrawCard();             // 山札からランダムに1枚(TwoPlayerShop2D.Deck.cs)
            if (slot.product < 0) yield break;     // 山札が空(次に棚が回ってきたときに引く)
            // 取ったばかりの商品と同じ物を、同じ場所にすぐ置かない(掴み合いのあとなどに、商品が増えたように見えるため)
            int takenCard = taken != null && infoOf.TryGetValue(taken, out var takenInfo) ? System.Array.IndexOf(productList, takenInfo) : -1;
            if (slot.product == takenCard && deck.Count > 0)
            {
                int again = DrawCard();
                ReturnCard(slot.product);
                slot.product = again;
                if (slot.product < 0) yield break;
            }
        }
        PlaceProduct(slot);
        // 詰めて並べているときは、空いた場所に入らない商品なら引き直す(4回まで)
        for (int t = 0; t < 4 && shelfPacked && UseDeck && slot.go != null && shelfPoses.TryGetValue(slot.go, out var ps) && ps.over > 1f; t++)
        {
            ReturnCard(slot.product);
            ForgetShelfProduct(slot.go);
            slot.product = DrawCard();
            if (slot.product < 0) break;
            PlaceProduct(slot);
        }
    }

    GameObject MakeSprite(string objName, Vector2 pos, ProductShape shape, Color color, int layer, Sprite image = null)
    {
        var go = new GameObject(objName);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(productSize, productSize, 1f);   // 図形の絵は 1x1 に収まる

        var sr = go.AddComponent<SpriteRenderer>();
        if (image != null)
        {
            // 用意した画像: 色はそのまま、当たり判定は画像の形を簡単にしたもの(TwoPlayerShop2D.Products.cs)
            // (当たり判定は画像を入れる前に付ける。先に画像を入れると、Unity が細かすぎる形を自動で作って重くなる)
            go.AddComponent<PolygonCollider2D>().points = SimpleOutline(image);
            sr.sprite = image;
            sr.color = Color.white;
            Vector2 size = image.bounds.size;
            float scale = productSize / Mathf.Max(size.x, size.y, 0.01f);
            go.transform.localScale = new Vector3(scale, scale, 1f);
        }
        else
        {
            sr.sprite = GetShapeSprite(shape);
            sr.color = color;
            if (shape == ProductShape.Circle) go.AddComponent<CircleCollider2D>();
            else if (shape == ProductShape.Square) go.AddComponent<BoxCollider2D>();
            else go.AddComponent<PolygonCollider2D>().points = ShapePoints(shape);   // 見た目と同じ形の当たり判定
        }

        go.layer = layer;
        return go;
    }

    void RegisterProduct(GameObject go)
    {
        originalColors[go] = go.GetComponent<SpriteRenderer>().color;
        foreach (var col in go.GetComponentsInChildren<Collider2D>())
            products[col] = go;
    }

    Player CreatePlayer(string pname, int screen, int ownLayer, Color color, Sprite cursorSprite, Vector2 startPos)
    {
        var p = new Player { name = pname, screen = screen, layer = ownLayer, color = color, shopPos = startPos, ownPos = Vector2.zero };

        // 棚画面に出すカーソル(レイヤー: 棚)
        // 3Dモデルのカーソル(TwoPlayerShop2D.CursorModel.cs)。2P が空なら 1P と同じモデル
        GameObject model = pname == "1P" ? p1CursorModel : (p2CursorModel != null ? p2CursorModel : p1CursorModel);
        bool mirror = pname == "2P" && mirrorP2CursorModel;
        if (model != null)
        {
            p.cursorShop = MakeModelCursor($"Cursor_{pname}_Shop", layerShop, model, mirror).transform;
            p.cursorShop.position = startPos;
            p.cursorOwn = MakeModelCursor($"Cursor_{pname}_Own", ownLayer, model, mirror).transform;
            p.cursorOwn.position = Vector2.zero;
            AddCursorOutline(p.cursorShop, model, color);   // 手の縁を、枠と同じプレイヤーの色で縁取る(TwoPlayerShop2D.CursorModel.cs)
            AddCursorOutline(p.cursorOwn, model, color);
            if (!cursorMotionAnimate) PlayCursorMotion(p, false);   // 最初は離した形(TwoPlayerShop2D.CursorModel.cs)
            TintCursorModel(p.cursorShop, color);   // どちらの手か分かるように、プレイヤーの色をうっすら付ける
            TintCursorModel(p.cursorOwn, color);
            AddCursorLabel(p, color);               // 棚の画面の手のそばに「1P」「2P」
            return p;
        }

        p.cursorShop = MakeCursor($"Cursor_{pname}_Shop", color, layerShop, cursorSprite).transform;
        p.cursorShop.position = startPos;

        // 自分の画面に出すカーソル(商品を落とす位置を選ぶ用)
        p.cursorOwn = MakeCursor($"Cursor_{pname}_Own", color, ownLayer, cursorSprite).transform;
        p.cursorOwn.position = Vector2.zero;
        AddCursorLabel(p, color);   // 棚の画面のカーソルのそばに「1P」「2P」(TwoPlayerShop2D.CursorModel.cs)
        return p;
    }

    GameObject MakeCursor(string objName, Color color, int layer, Sprite customSprite)
    {
        var go = new GameObject(objName);
        var sr = go.AddComponent<SpriteRenderer>();

        if (customSprite != null)
        {
            sr.sprite = customSprite;
            sr.color = Color.white;      // 画像そのままの色で表示
        }
        else
        {
            sr.sprite = GetArrowSprite();
            sr.color = color;            // 自動生成の矢印は1P赤/2P青で着色
        }

        // 縦横の長いほうを cursorScale の長さにそろえる(大きい画像でも巨大にならない)
        Vector2 size = sr.sprite.bounds.size;
        float scale = cursorScale / Mathf.Max(size.x, size.y, 0.01f);
        go.transform.localScale = new Vector3(scale, scale, 1f);

        sr.sortingOrder = CursorOrder;   // 商品・画面の枠より常に手前
        go.layer = layer;
        // カーソルにコライダーは付けない(掴み判定の邪魔になるため)
        return go;
    }

    void ArrangeCameras()
    {
        for (int i = 0; i < switcher.screens.Length; i++)
        {
            var cam = switcher.screens[i].camera;
            if (cam == null) continue;

            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;
        }
    }

    // 指定レイヤー(=その画面だけ)に映る床と左右の壁を作る
    void CreateFloor(int layer)
    {
        var root = new GameObject($"Floor_Layer{layer}");
        root.layer = layer;

        // 床(見える)
        var floor = new GameObject("Floor");
        floor.transform.SetParent(root.transform);
        floor.layer = layer;
        floor.transform.position = new Vector3(0f, floorY - deskThickness / 2f, 0f);
        floor.transform.localScale = new Vector3(DeskOuterX * 2f, deskThickness, 1f);
        floors.Add(floor.transform);
        appliedFloorY = floorY;
        appliedWallX = DeskOuterX;
        var sr = floor.AddComponent<SpriteRenderer>();
        sr.sprite = GetSquareSprite();
        sr.color = new Color(0.2f, 0.2f, 0.2f, 0.9f);
        sr.sortingOrder = -10;
        floor.AddComponent<BoxCollider2D>();

        // 左右の壁(見えない)
        for (int i = 0; i < 2; i++)
        {
            float sign = i == 0 ? -1f : 1f;
            var wall = new GameObject(i == 0 ? "WallLeft" : "WallRight");
            wall.transform.SetParent(root.transform);
            wall.layer = layer;
            wall.transform.position = new Vector3(sign * (DeskOuterX + 0.5f), 0f, 0f);
            wall.transform.localScale = new Vector3(1f, 40f, 1f);
            wall.AddComponent<BoxCollider2D>().size = Vector2.one;
        }
    }

    // ---------- メインループ ----------

    void Update()
    {
        // Esc でゲームを終わらせる(コントローラー登録の途中は、登録をやめるほうに使う。TwoPlayerShop2D.Pads.cs)
        if (quitOnEscape && padRegisterStep == 0 && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Debug.Log("[Shop2D] Esc でゲームを終わらせる");
            Application.Quit();
        }
        if (switcher == null || p1 == null) return;

        ApplyMonitorMode();
        ApplyPlayerLayout();
        if (floorY != appliedFloorY || DeskOuterX != appliedWallX || deskThickness != appliedDeskThickness ||
            deskHitSize != appliedDeskHitSize || deskHitOffset != appliedDeskHitOffset) ApplyFloorY();
        UpdateDeskLook();            // 机の画像・3Dモデル(TwoPlayerShop2D.Desk.cs)

        ApplyBagTotalVisibility();   // 合計金額の表示の ON/OFF(エントリー画面でも同じ。TwoPlayerShop2D.Bag.cs)
        ApplyBagFrameVisibility();   // 仮の袋の白いふちを見せるか(TwoPlayerShop2D.Bag.cs)
        UpdateMenuLabels();          // この試合の献立と、そろった食材(TwoPlayerShop2D.Menu.cs)
        // 袋の位置・大きさを変えたら、壁(当たり判定)と合計金額の表示も動かす(エントリー画面で調整しているときも。
        // タイムアップのあとは、持ち上げた袋がずれないように動かさない)
        if (createBag && p1.bag != null && !(showResultOnTimeUp && IsTimeUp) &&
            (bagX != appliedBagX || bagWidth != appliedBagWidth || bagHeight != appliedBagHeight ||
             bagWallThickness != appliedBagWall || BagFloorY != appliedBagFloorY ||
             bagWallOuterThickness != appliedBagOuter || bagWallOuterSlope != appliedBagOuterSlope || bagHitSize != appliedBagHitSize || bagHitOffset != appliedBagHitOffset)) LayoutBags();

        // エントリー画面: 2人が A で参加 → カウントダウン → 開始(TwoPlayerShop2D.Entry.cs)
        if (UpdateEntry()) return;
        // 特殊モード「ネオン射撃」中は、詰め放題バトルを止めて射撃だけ動かす(TwoPlayerShop2D.Shooter.cs)
        if (shooterOn) { UpdateShooter(); return; }

        // タイムアップ: 操作と点数を止めて、勝ち負けを出す(Aでもう一度)
        if (showResultOnTimeUp && IsTimeUp) { UpdateResult(); return; }
        if (createBag && p1.bag != null)
        {
            CheckBag(p1);
            CheckBag(p2);
        }

        // コントローラー登録中(F2)はゲームを止める(TwoPlayerShop2D.Pads.cs)
        if (UpdatePadRegistration()) return;

        // 参加(登録したコントローラーを 1P/2P に。登録が無ければ A ボタンを押した順に 1P→2P)
        TryAssignPads(out bool joined1, out bool joined2);

        bool press1 = !joined1 && Grab1PPressed();   // 参加したフレームのAボタンは「掴む」として扱わない
        bool press2 = !joined2 && Grab2PPressed();
        // 掴み合いが終わった直後は、連打の続きの A を「掴む・離す」にしない(勝った人がすぐ商品を落とす・負けた人が別の商品を取るのを防ぐ)
        if (clash == null && Time.time < clashInputLockUntil) press1 = press2 = false;
        bool kick1 = Kick1PPressed(), kick2 = Kick2PPressed();

        if (clash != null)
        {
            // 掴み合い中: カーソルは止めて、Aボタンは連打(またはゲージを止める)に使う
            MoveCursor(p1, Vector2.zero);
            MoveCursor(p2, Vector2.zero);
            UpdateClash(press1, press2);
            return;
        }

        // キックのチュートリアル(段ボールイベント)の間は、キック(X)だけ使える。カーソル・掴む/離す・回すは止める(TwoPlayerShop2D.BoxEvent.cs)
        if (boxEventActive)
        {
            MoveCursor(p1, Vector2.zero);
            MoveCursor(p2, Vector2.zero);
            if (kick1) ToggleKick(p1);
            if (kick2) ToggleKick(p2);
            UpdateKick(p1);
            UpdateKick(p2);
            return;
        }

        // キックのゲージ中はカーソルを止める
        MoveCursor(p1, p1.kick != null ? Vector2.zero : GetMove1P());
        MoveCursor(p2, p2.kick != null ? Vector2.zero : GetMove2P());

        if (kick1) ToggleKick(p1);
        if (kick2) ToggleKick(p2);

        // キックのゲージ中は A を使わない(威力を決めるのは X。TwoPlayerShop2D.Kick.cs の ToggleKick)
        if (press1 && p1.kick == null) PressAction(p1);
        if (press2 && p2.kick == null) PressAction(p2);

        // RB: 時計回り / LB: 反時計回り に持っている商品を回す(押しているあいだ少しずつ。rotateHoldContinuous OFF なら押すたびに90度)
        if (rotateHoldContinuous)
        {
            RotateHeld(p1, RotateDir(0, true) * rotateHoldSpeed * Time.deltaTime);
            RotateHeld(p2, RotateDir(1, true) * rotateHoldSpeed * Time.deltaTime);
        }
        else
        {
            RotateHeld(p1, RotateDir(0, false) * 90f);
            RotateHeld(p2, RotateDir(1, false) * 90f);
        }

        UpdateKick(p1);
        UpdateKick(p2);
    }

    // Inspector で床の高さを変えたら、床を動かす
    void ApplyFloorY()
    {
        appliedFloorY = floorY;
        appliedWallX = DeskOuterX;
        appliedDeskThickness = deskThickness;
        appliedDeskHitSize = deskHitSize;
        appliedDeskHitOffset = deskHitOffset;
        foreach (var f in floors)
        {
            // 机(当たり判定)。机の当たり判定だけの足し引き・ずらし(Desk Hit Size / Offset)をする。上の面は floorY + ずらし
            float h = Mathf.Max(0.05f, deskThickness + deskHitSize.y);
            f.position = new Vector3(deskHitOffset.x, floorY + deskHitOffset.y - h / 2f, f.position.z);
            f.localScale = new Vector3(Mathf.Max(0.1f, DeskOuterX * 2f + deskHitSize.x), h, 1f);
            // 左右の壁も範囲の端へ
            var left = f.parent != null ? f.parent.Find("WallLeft") : null;
            var right = f.parent != null ? f.parent.Find("WallRight") : null;
            if (left != null) left.position = new Vector3(-(DeskOuterX + 0.5f), 0f, 0f);
            if (right != null) right.position = new Vector3(DeskOuterX + 0.5f, 0f, 0f);
        }

        // 床の上で止まっている商品を起こす(床を下げたとき宙に浮いたままにならないように)
        foreach (var go in originalColors.Keys)
        {
            var rb = go != null ? go.GetComponent<Rigidbody2D>() : null;
            if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic) rb.WakeUp();
        }
    }

    void TryAssignPads(out bool joined1, out bool joined2)
    {
        joined1 = joined2 = false;

        // 抜かれたコントローラーは外す
        if (pad1 != null && !pad1.added) pad1 = null;
        if (pad2 != null && !pad2.added) pad2 = null;

        if (HasPadRegistration) AssignRegisteredPads();   // 登録したコントローラー(TwoPlayerShop2D.Pads.cs)
        bool fixed1 = HasPadRegistration && SavedPadId(0) != "", fixed2 = HasPadRegistration && SavedPadId(1) != "";

        foreach (var g in Gamepad.all)
        {
            if (g == pad1 || g == pad2 || IsRegisteredPad(g)) continue;   // 登録したものは、決まった方にだけ入る
            if (!g.buttonSouth.wasPressedThisFrame && !g.startButton.wasPressedThisFrame) continue;

            if (pad1 == null && !fixed1) { pad1 = keptPad1 = g; joined1 = true; Debug.Log($"[Shop2D] 1Pに割り当て: {g.displayName}"); }
            else if (pad2 == null && !fixed2) { pad2 = keptPad2 = g; joined2 = true; Debug.Log($"[Shop2D] 2Pに割り当て: {g.displayName}"); }
        }
    }

    void MoveCursor(Player p, Vector2 input)
    {
        Vector2 delta = input * cursorSpeed * Time.deltaTime;

        // 操作中の画面の位置だけを動かす
        if (p.inShop) p.shopPos = ClampToShopView(p.shopPos + delta);
        else if (horizontalOnlyOnOwnScreen)
            p.ownPos = new Vector2(Mathf.Clamp(p.ownPos.x + delta.x, -(wallX - 0.4f), wallX - 0.4f), dropHeight + p.stackShift);   // 自分の画面では横移動だけ(左右は範囲の中。積み上げでカメラが上がったら一緒に)
        else
        {
            // 上下にも動ける(範囲の中、床より上)
            Vector2 view = PlayerViewSize();
            p.ownPos = new Vector2(Mathf.Clamp(p.ownPos.x + delta.x, -(wallX - 0.4f), wallX - 0.4f),
                                   Mathf.Clamp(p.ownPos.y + delta.y, floorY + 1f + p.stackShift, view.y / 2f - 0.4f + p.stackShift));
        }

        p.cursorShop.position = p.shopPos;
        p.cursorOwn.position = p.ownPos;

        // 操作中の画面のカーソルだけ表示する
        p.cursorShop.gameObject.SetActive(p.inShop);
        p.cursorOwn.gameObject.SetActive(!p.inShop);

        // 掴んでいる商品はカーソルについてくる
        if (p.held != null)
            p.held.transform.position = new Vector3(p.ownPos.x, p.ownPos.y, 0f);
    }

    static Vector2 ClampToView(Vector2 v)
    {
        return new Vector2(Mathf.Clamp(v.x, -8.5f, 8.5f), Mathf.Clamp(v.y, -4.5f, 4.5f));
    }

    // Aボタン: 棚なら「掴む」、自分の画面なら「離す」
    void PressAction(Player p)
    {
        if (p.inShop) TryPickUp(p);
        else Drop(p);
    }

    void TryPickUp(Player p)
    {
        // 段ボールイベントの間は、棚の商品を取れない(TwoPlayerShop2D.BoxEvent.cs)
        if (boxEventActive) { lastEvent = $"{p.name}: 段ボールで棚がふさがれている。キックで壊そう"; return; }
        // 棚がスライドしている間は取れない(TwoPlayerShop2D.Shelf.cs)
        if (sliding) { lastEvent = $"{p.name}: 棚がスライド中なので取れない"; return; }

        // もう1人が grabWindow 秒以内に取った商品の場所なら、掴み合い
        var other = p == p1 ? p2 : p1;
        if (clashEnabled && grabWindow > 0f && other.lastTaken != null && other.held == other.lastTaken &&
            Time.time - other.lastTakenTime <= grabWindow &&
            other.lastTakenBounds.Contains(new Vector3(p.shopPos.x, p.shopPos.y, other.lastTakenBounds.center.z)))
        {
            var taken = other.lastTaken;
            // 取った人の画面から棚へ戻す
            other.held = null;
            PlayCursorMotion(other, false);   // 掴み合いで取られたので、手は「はなす」
            other.inShop = true;
            other.lastTaken = null;
            SetLayer(taken, layerShop);
            taken.transform.position = other.lastTakenShelfPos;
            StartClash(taken);
            return;
        }

        Collider2D col = Physics2D.OverlapPoint(p.shopPos, 1 << layerShop);
        if (col == null || !products.TryGetValue(col, out var go)) return;
        // 棚の商品は、全部が画面に映っていないと取れない(TwoPlayerShop2D.Shelf.cs)
        // shelfGrabCutOff が ON なら、見切れていても取れる(カーソルは画面の中なので、見えている所にかざしている)
        if (!shelfGrabCutOff && slotOf.ContainsKey(go) && !CanGrabOnShelf(go)) { lastEvent = $"{go.name} は画面に全部映っていないので取れない"; return; }
        TakeProduct(p, go);
    }

    // 商品を自分の画面へ移し、カーソルも自分の画面へ
    void TakeProduct(Player p, GameObject go)
    {
        // 掴み合いの判定用に、棚での場所を覚えておく
        p.lastTaken = go;
        p.lastTakenTime = Time.time;
        p.lastTakenShelfPos = go.transform.position;
        var cols = go.GetComponentsInChildren<Collider2D>();
        p.lastTakenBounds = cols.Length > 0 ? cols[0].bounds : new Bounds(go.transform.position, Vector3.one);
        foreach (var c in cols) p.lastTakenBounds.Encapsulate(c.bounds);

        SetLayer(go, p.layer);
        var sr = go.GetComponent<SpriteRenderer>();
        sr.color = originalColors[go];
        sr.sortingOrder = 999;   // 持ち運び中は手前に

        // 持ち運び中は物理を止める(他の商品を押しのけない)
        foreach (var c in go.GetComponentsInChildren<Collider2D>()) c.isTrigger = true;
        var rb = go.GetComponent<Rigidbody2D>();
        if (rb == null) rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        // 向きは棚に置かれていたまま(乱雑に置いた角度を保つ。2026-11-26 プログラマー)

        // 棚から取ったので、その場所に補充する(1回だけ)
        // (補充しないときも、棚の商品の一覧からは外す。並べ直しで棚へ戻されないように)
        if (slotOf.TryGetValue(go, out var slot))
        {
            slotOf.Remove(go);
            slot.go = null;
            if (UseDeck) { ReturnCard(slot.product); slot.product = -1; }   // 取った商品のカードは山札に戻る
            SetSlotTag(slot);
            if (refillShelf) StartCoroutine(RefillLater(slot, go));
        }

        p.held = go;
        PlayCursorMotion(p, true);    // 手のモーション「つかむ」(TwoPlayerShop2D.CursorModel.cs)
        p.ownPos = new Vector2(0f, dropHeight + p.stackShift);   // 自分の画面の上のほう(dropHeight。積み上げでカメラが上がった分も)から始める
        p.inShop = false;
        go.transform.position = new Vector3(p.ownPos.x, p.ownPos.y, 0f);

        lastEvent = $"{p.name}が {go.name} を掴んだ → 画面{p.screen + 1}へ移動(Aで離す)";
        Debug.Log($"[Shop2D] {lastEvent}");
    }

    // 自分の画面で持っている商品を、時計回りに degrees 度回す(離したあとも向きはそのまま)
    void RotateHeld(Player p, float degrees)
    {
        if (!rotateHeldProduct || p.held == null || p.inShop || degrees == 0f) return;
        p.held.transform.Rotate(0f, 0f, -degrees);
        lastEvent = $"{p.name}が {p.held.name} を回した({Mathf.RoundToInt(p.held.transform.eulerAngles.z)}度)";
    }

    void Drop(Player p)
    {
        if (p.held == null) { p.inShop = true; return; }

        var go = p.held;

        // 今のカーソル位置から自由落下させる
        go.transform.position = new Vector3(p.ownPos.x, p.ownPos.y, 0f);
        go.GetComponent<SpriteRenderer>().sortingOrder = ++dropOrder;

        foreach (var c in go.GetComponentsInChildren<Collider2D>()) c.isTrigger = false;
        var rb = go.GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = gravityScale;
        rb.linearVelocity = Vector2.zero;
        rb.freezeRotation = freezeRotation;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;   // 袋が強く揺れても、ふちをすり抜けないように
        // 物理の重さ(mass)は、ふつうは全部 1。商品ごとの重さ(袋が破れる重さ)を mass にすると、重い商品(3)と軽い商品(0.5)の差が大きく、
        // 軽い商品が押されて袋のふちをすり抜けやすくなった。Weight Affects Physics を ON にしたときだけ重さを使う
        rb.mass = weightAffectsPhysics ? Mathf.Max(0.01f, WeightOf(go)) : 1f;

        if (!p.dropped.Contains(go)) p.dropped.Add(go);

        lastEvent = $"{p.name}が {go.name} を離した → 落下 / カーソルは棚へ戻る";
        Debug.Log($"[Shop2D] {lastEvent}");

        p.held = null;
        p.inShop = true;
        PlayCursorMotion(p, false);   // 手のモーション「はなす」(TwoPlayerShop2D.CursorModel.cs)
    }

    // ---------- 画面上の表示 ----------

    void OnGUI()
    {
        if (!showOverlayLabel || switcher == null) return;
        if (textFont != null) GUI.skin.font = textFont;   // 左上の確認用表示も同じフォントに
        // 解像度が高い画面でも読める大きさにする(高さ 1080 を基準)
        float guiScale = Mathf.Max(1f, Screen.height / 1080f) * Mathf.Max(0.5f, textScale / 2f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(guiScale, guiScale, 1f));
        GUI.Label(new Rect(10, 34, 1100, 24), $"{lastEvent}");
        GUI.Label(new Rect(10, 58, 1100, 24), $"接続中のコントローラー: {PadCount}台");
        string wait = HasPadRegistration ? "未接続(登録したコントローラーをつなぐ)" : "未参加(コントローラーのAボタンを押す)";
        GUI.Label(new Rect(10, 82, 1100, 24),
            "1P: " + (pad1 != null ? PadLabel(pad1) : wait) + " / 2P: " + (pad2 != null ? PadLabel(pad2) : wait) +
            (HasPadRegistration ? "(登録済み。F2 かビューボタン長押しで登録し直す)" : "(F2 かビューボタン長押しでコントローラー登録)"));
    }
}