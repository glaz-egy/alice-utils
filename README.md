# Alice Utils

Unity 2022.3.22f1 向けの制作ツールです。VCC の「Manage Project」で用途に合うパッケージを1つ選んでください。

| パッケージ | 主な用途 | 導入される依存パッケージ |
| --- | --- | --- |
| Alice Unity Utils | Hierarchy のタグ、Project のフォルダー表示、Assets 履歴、共通設定と Core API | 単体で利用可能 |
| Alice Avatar Utils | VRChat アバターの診断、テクスチャ最適化、マテリアルスロット削減 | Alice Unity Utils、VRChat SDK Base・Avatars 3.10.0 以上、NDMF 1.14.0 以上 |
| Alice World Utils | ワールド制作から共通の作業環境を開く | Alice Unity Utils |

## VCC での導入

1. 公開後、この GitHub リポジトリの **Deployments → github-pages** から配布一覧 `index.json` の URL をコピーします。
2. VCC の **Settings → Packages → Add Repository** に URL を入力し、一覧に「Alice Utils」と3パッケージが表示されることを確認して追加します。
3. Avatar 用を使う場合は、同じ画面に NDMF の配布一覧も登録します。[NDMF 配布一覧](https://vpm.nadena.dev/vpm.json)
4. 対象プロジェクトの **Manage Project** でパッケージを追加し、Unity を開きます。上部の **Tools** から用途に合わせて **Alice Unity Utils → Open**、**Alice Avatar Utils → Open**、**Alice World Utils → Open** を選びます。

## ローカルでの配布確認

Python 3.9 以上を使い、開発元のルートから実行します。ビルド時は新規または空のディレクトリを指定してください。すでに `dist/preview` に生成済みの一覧と ZIP がある場合は、2行目だけで配信できます。

```console
python scripts/build_vpm.py --output dist/preview
python -m http.server 8765 --bind 127.0.0.1 --directory dist/preview
```

VCC に `http://127.0.0.1:8765/index.json` を登録します。検証用の Unity 2022.3.22f1 プロジェクトを3つ用意し、共通単体、Avatar SDK 入りに Avatar、World SDK 入りに World をそれぞれ導入してください。各プロジェクトで Console のコンパイル結果と上記メニューを確認します。World の導入後は Manage Project で Avatar SDK と NDMF が追加されていないことも確認してください。検証後は VCC の一覧からローカル登録を削除します。

## GitHub での公開手順

リポジトリ作成後、**Settings → Pages → Source** で **GitHub Actions** を選びます。**Settings → Secrets and variables → Actions → Variables** に公開用メールアドレス `VPM_CONTACT_EMAIL` を設定してください。アドレスは配布一覧とパッケージに掲載されます。

既定ブランチで **Actions → Publish Alice Utils VPM → Run workflow** を実行します。各パッケージの版ごとに ZIP が Releases に追加され、過去版を含む一覧が Pages に公開されます。公開済みのパッケージを変更した場合は、その `package.json` の版を上げてください。Git 管理対象と配布内容の照合は、リポジトリ上でビルドコマンドに `--check-git` を付けてローカルでも実行できます。
