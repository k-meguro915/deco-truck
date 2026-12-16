ゲームのデータの置き場所
・Resources：ゲームが読み込むデータアセット（依頼・エリア・届け先・パーツ・環境プリセット・ノベルの台本とイベント・出発ICの表）
  Unity は Resources という名前のフォルダならどこでも読むので、読み込みのパスは "Jobs" "Parts" などのまま
・Csv：データの元の CSV（依頼・ノベルの台本）。メニューで Resources のアセットに取り込む
・Environments：環境プリセットが使う画面の仕上げ（Post）と空の材質（Sky）
画像・モデル・音・シェーダーなどの素材は、今までどおり DekotoraLegend/Resources にある
