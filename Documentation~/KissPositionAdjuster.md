# Kissギミック位置調整

導入済みのRealKissSystemとJustKissSFXの位置を、アバターの現在の顔形状から推定します。商用アセットは別途入手し、プロジェクトへインポートしてください。アバターへの導入には下記のKiss Gimmick Setupを使えます。初期対応はRealKissSystem 1.4.0のMA版とJustKissSFX 1.11のMA版（通常／WD Off）です。移動ルートと追従構造を確認できる構成を対象にします。

## 導入

RealKissSystem 1.4.0 MA版、JustKissSFX 1.11 MA版（通常またはWD Off）とModular Avatarを各自のプロジェクトへインポートします。Toolkitに商用Prefabや音源は含まれません。JustKissSFXの公式2版は同じパスを使用するため、現在インポートされている版を確認してください。

1. Avatar Setup → Kiss Gimmick Setupを開き、Hierarchyからアバターまたは子を追加します。複数選択も可能です。
2. 導入するギミックとPrefabを選択します。両ギミックは初期状態でOFFです。
3. 自動位置調整の可否確認は任意です。実行時には現在の顔とPrefab構造を確認します。RealKissはHead配下で主Contactを口元へ、JustKissSFXはアバター直下でCenterOfHeadを鼻候補へ合わせます。
4. 顔解析に失敗した場合は、設定に従いPrefabだけを導入するかスキップします。位置調整をOFFにするとPrefabのみ導入します。構造や依存が不足する場合は停止します。
5. 導入済みはスキップします。「削除して入れ直す」では既存の位置・Overrideを失います。判定が曖昧な構成はHierarchyで確認してください。実行結果はアバター・ギミックごとに表示されます。一括処理をUndo／Redoできます。
6. 「位置調整の詳細設定を開く」で対象一覧を引き継ぎます。Project内Prefabの直接編集は対象外です。

## 位置調整の操作

1. Hierarchyにあるアバター、またはその子を選択します。
2. `Tools > VRC Avatar Toolkit Plus > Kiss Gimmick Position Adjuster` を開き、必要なら「Hierarchy の現在選択から設定」を押します。
3. 調整するギミックを選び「自動位置推定」を押します。同種が複数ある場合は対象Transformを確認して明示選択します。
4. Scene Viewで色付きの候補とContactの範囲、JustKissSFXの音源位置を確認します。推定直後は既存の配置を候補にします。基準へリセットすると推定位置になり、現在位置へ戻すと適用済みの位置に戻ります。Xはアバターの右、Yは上、Zは前、単位はワールド空間のmm相当です。数値、±30 mmスライダー、0.5 mmボタン、Scene Viewハンドルで調整できます。解析失敗時は安全に移動できる既存Contactの現在位置を基準にします。
5. 「調整結果を適用」を押します。変更はHierarchy側に記録され、Undoでまとめて戻せます。「プレビュー解除」は配置を変更せずに候補を消します。Undo／Redoや顔・構成の変更後は、必要に応じて再検出・再推定してください。

| JustKissSFXの配置基準 | 動作 |
| --- | --- |
| 鼻先候補（標準） | 口元より上の、正面に向いた突出部を使う。鼻が不明瞭な場合は警告付きで中点の仮候補を表示 |
| 鼻と口の中点 | 鼻候補と口の前方表面の間に配置 |
| 口元候補 | 複数のVisemeが一致した口元を使用 |

## 推定と制限

- Avatar Descriptorで指定したVisemeと、現在のボーン・BlendShapeを反映した顔メッシュを使います。RealKissは口元候補を前向きの面へ投影します。面が見つからないときは警告付きで口元候補を残します。
- 位置のみを変えます。回転、Scale、Radius、Height、既存のParent Constraintオフセットは維持します。CenterOfHeadへ追従する音源は、追従を維持したまま一緒に移動します。
- Prefab AssetとPrefabモードは対象外です。VisemeやHumanoid Headが不足する場合、追従構造を確認できない場合、負・非一様・せん断を含むScaleの場合、解析または適用を停止します。鼻が平坦な場合などは側面から調整してください。
- プレビューはEditor上の位置予測です。ビルド後の位置、VRChat内の発火距離、音の聞こえ方は実際の条件で確認してください。

RKSActivator は専用導入ウィンドウで個別に選択できます。右人差し指の末節にPrefabの既定姿勢で取り付けます。顔の自動調整は不要です。Scene View の位置プレビュー中は標準Gizmosを一時非表示にし、選択したギミックのContactワイヤーを候補位置に表示します。適用・解除・ウィンドウ終了時に表示を戻します。
