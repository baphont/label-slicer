<img src="assets/jc-work.svg" alt="JC.WORK" width="175">

# Label Slicer｜JC.WORK

Windows 標籤裁切工具

**[下載 Label Slicer v1.2.3 · Windows x64](https://github.com/baphont/label-slicer/raw/refs/heads/main/downloads/LabelSlicer.exe)**　·　[SHA-256](downloads/SHA256SUMS.txt)　·　[jc.work](https://link.jc-factory.net/)

把多張服務單排在一起的 PDF 拆成自訂大小的標籤，預設 **100 × 150 mm**。一次開啟多份檔案，逐張勾選、另存或列印。Windows 10 / 11 x64，繁體中文介面，免安裝。

Split shipping sheets into custom-size thermal labels on Windows. Review each crop, select the labels you need and export a PDF or print locally. The UI is in Traditional Chinese.

## 無標題列介面

拖曳頂端空白處移動視窗，雙擊可最大化或還原。右鍵開啟視窗選單，按右上角 × 關閉。左下角可切換配色。

| 深色 · 原配色 | 淺色 · 焙茶 |
| --- | --- |
| ![Label Slicer dark](docs/preview.png) | ![Label Slicer light](docs/light.png) |

[小視窗預覽](docs/compact.png)

## 換紙不必重新裁切

按上方的 **紙張**，左側選尺寸，右側立即預覽。按 **套用尺寸** 後，待印清單和勾選會保留。標籤與 LOGO 共用紙張。LOGO 開啟自動鋪滿時忽略四邊留白，關閉後會沿用原本的留白。

![紙張設定，選用 60 × 40 mm 並保留 2 mm 白邊](docs/paper.png)

- **換常用紙**　點 100 × 150、100 × 100、80 × 50、60 × 40、50 × 30 或 40 × 30 mm。下拉選單有最近六種尺寸、4 × 6 吋（101.6 × 152.4 mm）、A6 與 A4。恢復預設可回到 100 × 150 mm、零留白。
- **自訂紙張**　輸入寬與高，每邊 5–500 mm，可精確到 0.1 mm。中間的 ⇄ 交換寬高。四邊留白依毫米計算，套用前請檢查紙邊和條碼大小。
- **方向與比例**　自動旋轉會在紙張與圖稿方向相反時順時針轉 90°，可取消。若裁切範本已指定轉正，則優先沿用。標籤等比例置中，不拉伸或鋪滿裁掉內容。紙張只影響輸出，原稿的偵測方式和分格由「裁切範本」控制。
- **印表機**　選實際裝入的紙張。遇到驅動不支援時，先在驅動新增尺寸或另存 PDF。驅動有不可列印邊界時，直接列印會等比例縮進可印區。改用小紙張時，請先以樣張測試條碼辨識。

## 三種裁切方式

| 原稿 | 選「裁切範本」 | 操作 |
| --- | --- | --- |
| 交貨便服務單 | 交貨便 · 自動偵測虛線 | 辨識外框、碼區特徵和裁切間距。遇到疑似截斷的單據會停下。 |
| 一頁一張的 PDF | 整頁 | 依比例置中，可裁掉四周多餘白邊。 |
| 其他規則排列的標籤 | 格線 | 每邊 1–6 格，指定各邊留白、欄間距與列間距。先看第一頁的分割線再套用。 |

![自訂 2 × 2 範本，畫面顯示原稿四個分割區](docs/grid.png)

例如原稿四邊各留 5%，中間的水平與垂直空隙各為 10%，可選 2 欄、2 列，四邊填 5、兩個間距填 10。左右值以紙寬計算，上下值以紙高計算。套用後，程式依序從左至右、由上而下重新勾選所有格子。**最後一頁有空格時請手動取消勾選。** 不同排列的 PDF 請分批處理。橫向格子可選擇順時針轉正。

## 預覽與輸出

1. 拖入 PDF。點選清單預覽，按空白鍵切換勾選。「原色預覽」只會改變螢幕顯示。
2. 核對張數、裁切範圍和條碼周圍的留白。偵測採幾何判斷，不會解碼或驗證物流條碼。
3. 「另存 PDF」依勾選順序輸出灰階點陣 PDF，依紙張產生頁面，每毫米最多 16 像素、長邊上限 4096 像素。若檔名已存在，請換一個檔名。用其他 PDF 閱讀器列印時選實際大小。
4. 要直接列印，請先裝好驅動、選定相符紙張，核對印表機與張數再送印。成功交給佇列後會清除勾選。驅動回報錯誤時先檢查佇列，避免重印。

**LOGO 列印** 可獨立開啟自己的圖片或選取 PDF 其中一頁。支援框選、平移、縮放、旋轉、反相、黑白分界、鋪滿和另存 PDF。鋪滿時會裁掉超出的部分，條碼類素材請保留完整靜區。程式內附的示範圖是通用紙箱。


| 深色 · 原配色 | 淺色 · 焙茶 |
| --- | --- |
| ![LOGO dark](docs/logo-dark.png) | ![LOGO light](docs/logo-light.png) |

**自動鋪滿**　開啟後，縮放欄會改成「出血量」。預設每邊 1.0 mm，可調 0～3 mm。圖案等比例放大，可拖曳選擇保留的部分。預覽和 PDF 顯示裁切後的紙面，直接列印時會多送出邊緣圖案供驅動裁切。原圖自帶的白框可先用「框選裁切」去掉。若實印右側仍有白邊，可試著將紙張寬度比實際尺寸加大 3～5 mm。這是紙張寬度的總增量，與每邊出血量分開設定。紙張尺寸會同步套用到寄件標籤。印表機無法印到的區域仍可能留白。

D520 的速度和濃度選項只適用於相符的藍牙驅動，預設跟隨驅動。如有手動指定，程式會嘗試在送印後還原設定，期間請勿同時安排其他列印工作。其他印表機依原驅動設定運作。

## 本機資料

標籤處理在本機完成，沒有訂單帳號、客戶資料庫或自動上傳功能。點選底部的 jc.work 才會在瀏覽器開啟品牌連結。設定獨立放在 `%LOCALAPPDATA%\jc.work\LabelSlicer\`。其中 `paper.xml` 記錄上次套用與最近紙張，`layout.xml` 記錄裁切範本，`artwork.xml` 可含上次載入的圖案和印表機名稱，請勿公開。關閉程式後可移走對應設定檔回復預設值。

## 建置與測試

在 64 位元 Windows 上使用 Windows PowerShell 5.1 或 PowerShell 7。需要 .NET Framework 4.8 及 Windows 內建的 PDF 和列印元件。程式不依賴 NuGet 或外部 PDF 套件。

```powershell
.\build.ps1 -Test
.\out\LabelSlicer.exe --export input.pdf output.pdf
.\out\LabelSlicer.exe --export input.pdf wide.pdf 60 40
Get-FileHash .\out\LabelSlicer.exe -Algorithm SHA256
```

`--export` 固定使用自動偵測，不讀取圖形介面的設定。省略寬高時輸出 100 × 150 mm，最後兩個數字依序代表寬與高（mm），小數點使用半形句點。成功回傳 0，轉檔失敗回傳 1，參數不完整回傳 2。合成測試會在 `out` 產生測試 PDF 和預覽，若已安裝 D520 驅動會讀取紙張設定。測試不會送出列印工作。實際紙張邊界、掃碼和速度仍需用自己的設備試印。

The release executable is unsigned. Verify the downloaded file against the checksum for that release. A local rebuild may have a different hash.

## 授權

程式碼及文件採 [MIT](LICENSE)。[應用程式圖示](assets/NOTICE.md) 保留品牌權利，可移除 `assets/app.png` 後自行建置。交貨便、7-ELEVEN 及印表機名稱僅供辨識相容格式與裝置，本工具為獨立開發。

[jc.work](https://link.jc-factory.net/)
