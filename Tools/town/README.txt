本物の地図から IC まわりの下道を作る道具（実寸 1:1）

出典：国土地理院「地理院タイル」（ベクトルタイル・道路中心線・基盤地図情報数値標高モデル・空中写真）を加工して作成
  ※ 作品を公開・販売するときは、この出典を必ずどこかに書くこと。
  ※ 使い方によっては測量法の申請が要る：https://www.gsi.go.jp/LAW/2930-index.html

使い方（Python 3。numpy opencv-python shapely mapbox-earcut mapbox-vector-tile pillow が要る）
  1. hamamatsu・tokyo・nagoya のフォルダーで、t と res という空のフォルダーを作る
  2. 地図を取り込む：
     浜松  python ../fetch.py 137.768 137.802 34.735 34.768
     東京  python ../fetch.py 139.606 139.640 35.608 35.640
     名古屋 python ../fetch.py 137.000 137.036 35.158 35.190
  3. python bake.py  → res に 〔名前〕.json（道筋・信号・小物）と 〔名前〕_mesh.bytes（形）ができる
     （外壁の絵は hamamatsu で python tex.py）
     nagoya と tokyo は python chk.py で、道筋の床が抜けていないか・物に当たらないかを調べられる（bad 0 ならよい）
  4. Assets/DekotoraLegend/Resources/Towns へ入れる
  5. 新しい IC を足すときは、Scripts/RealTown.cs の ExitFiles（出口）か EntryFiles（入口）に 1 行足す

動作確認：エディターで走行中に End キーを押すと、入口の下道 → 本線 → 出口の料金所の先 へ飛べる
