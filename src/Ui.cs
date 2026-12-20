using System;
using System.Globalization;
using System.Runtime.InteropServices;

// UI language is independent of number formatting, paper measurements and saved profiles.
internal static class Ui {
    [DllImport("kernel32.dll")] static extern ushort GetUserDefaultUILanguage();
    internal static string Resolve(string locale){
        string language=(locale??"").Trim().Replace('_','-').Split('-')[0].ToLowerInvariant();
        return language=="zh"?"zh-TW":language=="ja"?"ja-JP":"en-US";
    }
    static string Detect(){
        string preference=Environment.GetEnvironmentVariable("JC_UI_LANG");
        if(!String.IsNullOrWhiteSpace(preference))return Resolve(preference);
        try{return Resolve(CultureInfo.GetCultureInfo(GetUserDefaultUILanguage()).Name);}
        catch(CultureNotFoundException){return Resolve(CultureInfo.CurrentUICulture.Name);}
    }
    internal static readonly string Locale=Detect();
    internal static readonly System.Drawing.Font InterfaceFont=ReadFont();
    internal static readonly System.Drawing.FontFamily FontName=InterfaceFont.FontFamily;
    static System.Drawing.Font ReadFont(){
        using(var s=typeof(Ui).Assembly.GetManifestResourceStream("WAAKUFold-SemiBold.ttf"))
            return BrandFont.Load(s,10);
    }
    static string Pick(string zh,string en,string ja){
        return Locale=="zh-TW"?zh:Locale=="ja-JP"?ja:en;
    }
    internal static readonly string Stop=Pick("。",".","。");

    internal static readonly string Sample=Pick("示範圖案","Sample","サンプル");
    internal static readonly string Blank=Pick("標籤沒有可列印的圖案，請調整位置或黑白分界。","No printable artwork. Adjust the position or threshold.","印刷できる図柄がありません。位置またはしきい値を調整してください。");
    internal static readonly string PagePicker=Pick("LOGO 選頁 · ","Logo page · ","ロゴのページ選択 · ");
    internal static readonly string PreviousPage=Pick("上一頁","Previous","前のページ");
    internal static readonly string NextPage=Pick("下一頁","Next","次のページ");
    internal static readonly string Cancel=Pick("取消","Cancel","キャンセル");
    internal static readonly string UsePage=Pick("使用這一頁","Use this page","このページを使用");
    internal static readonly string Loading=Pick("載入預覽中…","Loading preview…","プレビューを読み込み中…");
    internal static readonly string LoadingSelection=Pick("正在載入選取頁面…","Loading selected page…","選択したページを読み込み中…");
    internal static readonly string PageSuffix=Pick(" 頁",""," ページ");
    internal static readonly string PageHint=Pick("只匯入選取的這一頁，之後可以裁切或旋轉。","Only this page will be imported. You can crop or rotate it later.","このページだけを取り込みます。後から切り抜きや回転ができます。");
    internal static readonly string PdfError=Pick("無法讀取 PDF，請確認檔案完整且已解除密碼保護。","Cannot read the PDF. Check that it is complete and unlocked.","PDF を読み込めません。ファイルの破損やパスワード保護をご確認ください。");
    internal static readonly string PrinterPrompt=Pick("請選印表機","Select printer","プリンターを選択");
    internal static readonly string LogoTitle=Pick("LOGO 列印｜JC.WAAKU","Print Logo｜JC.WAAKU","ロゴ印刷｜JC.WAAKU");
    internal static readonly string Paper=Pick("紙張   ","Paper ","用紙  ");
    internal static readonly string Applied=Pick("已套用 ","Applied ","適用済み · ");
    internal static readonly string Shared=Pick("，主清單同步使用。",". Also applied to the label list.","。ラベル一覧にも適用されます。");
    internal static readonly string PaperSize=Pick("列印尺寸","Paper size","用紙サイズ");
    internal static readonly string PaperTip=Pick("滿版仍有白邊，可將紙張尺寸加大 3～5 mm","White edge? Add 3–5 mm to paper size.","余白が残る場合は用紙設定を 3～5 mm 拡大");
    internal static readonly string LoadLogo=Pick("載入圖片 / PDF","Open image / PDF","画像・PDF を開く");
    internal static readonly string Crop=Pick("框選裁切","Crop","切り抜き");
    internal static readonly string Fit=Pick("置中適合","Fit","中央配置");
    internal static readonly string Reset=Pick("重設","Reset","リセット");
    internal static readonly string Rotation=Pick("旋轉角度","Rotation","回転角度");
    internal static readonly string Zoom=Pick("縮放  %","Zoom %","倍率 %");
    internal static readonly string EdgeBleed=Pick("每邊出血量（毫米）","Bleed per edge (mm)","各辺の塗り足し（mm）");
    internal static readonly string PerEdge=Pick("mm ／ 每邊","mm per edge","mm ／ 各辺");
    internal static readonly string Threshold=Pick("黑白分界","Threshold","しきい値");
    internal static readonly string Invert=Pick("反相","Invert","反転");
    internal static readonly string ThresholdHint=Pick("分界越高，印出的黑色區域越多。","Higher values print more black.","値を上げると黒く印刷される範囲が広がります。");

    internal static readonly string Printer=Pick("印表機","Printer","プリンター");
    internal static readonly string Refresh=Pick("重新整理","Refresh","更新");
    internal static readonly string LogoSpeed=Pick("LOGO 速度","Logo speed","ロゴ速度");
    internal static readonly string Default=Pick("跟隨驅動","Driver default","ドライバー設定");
    internal static readonly string Slowest=Pick("1　最慢","1  Slowest","1　最低速");
    internal static readonly string Slow=Pick("2　慢速","2  Slow","2　低速");
    internal static readonly string Fastest=Pick("6　最快","6  Fastest","6　最高速");
    internal static readonly string Lightest=Pick("　最淺","  Lightest","　最も薄い");
    internal static readonly string Darkest=Pick("　最深","  Darkest","　最も濃い");
    internal static readonly string Density=Pick("列印濃度","Density","印刷濃度");
    internal static readonly string Copies=Pick("列印張數","Copies","印刷枚数");
    internal static readonly string D520Tip=Pick("D520 送印時暫調速度和濃度，送完還原。請勿同時送其他列印。","D520 resets speed and density after printing.\nDo not send other jobs during printing.","D520 の速度・濃度は印刷後に戻ります。\n同時に他の印刷をしないでください。");
    internal static readonly string SavePdf=Pick("另存 PDF","Save PDF","PDF 保存");
    internal static readonly string PrintLogo=Pick("列印 LOGO","Print logo","ロゴ印刷");
    internal static readonly string Back=Pick("回到清單","Back to list","一覧へ戻る");

    internal static readonly string Drag=Pick("拖曳移動，滾輪縮放","Drag to move · Scroll to zoom","ドラッグで移動、ホイールで拡大縮小");
    internal static readonly string Fill=Pick("自動鋪滿","Auto fill","全面印刷");
    internal static readonly string White=Pick("白底預覽","White BG","白背景");
    internal static readonly string AutoSave=Pick("版面會自動儲存","Layout saves automatically.","レイアウトは自動保存されます。");
    internal static readonly string ApplyCrop=Pick("套用裁切","Apply crop","切り抜く");
    internal static readonly string Leave=Pick("尚未儲存設定，要離開嗎？","Exit without saving settings?","設定を保存せずに終了しますか？");
    internal static readonly string Loaded=Pick("已載入上次儲存的版面。","Previous layout loaded.","前回のレイアウトを読み込みました。");
    internal static readonly string Bleed=Pick("出血量","Bleed","塗り足し");
    internal static readonly string DragFill=Pick("拖曳取景，超出紙邊會裁切","Drag to crop at paper edges","ドラッグで印刷範囲を調整");
    internal static readonly string PrintCount=Pick("列印 LOGO   × ","Print logo  × ","ロゴ印刷  × ");
    internal static readonly string Saving=Pick("儲存版面中…","Saving layout…","レイアウトを保存中…");
    internal static readonly string Saved=Pick("版面已儲存　·　下次開啟自動載入","Layout saved. It will load next time.","保存しました。次回は自動で読み込みます。");

    internal static readonly string SaveFailed=Pick("儲存失敗：","Save failed: ","保存できませんでした：");
    internal static readonly string ImageFilter=Pick("圖片與 PDF|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.pdf|PDF 文件|*.pdf|圖片|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif","Images and PDF|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.pdf|PDF files|*.pdf|Images|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif","画像と PDF|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.pdf|PDF ファイル|*.pdf|画像|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif");
    internal static readonly string ChooseLogo=Pick("選擇 LOGO 圖片或 PDF","Select a logo image or PDF","ロゴの画像または PDF を選択");
    internal static readonly string Page=Pick("第 ","Page ","第 ");
    internal static readonly string PageSeparator=Pick(" 頁  ·  ","  ·  "," ページ  ·  ");
    internal static readonly string ImageError=Pick("檔案讀取失敗，請確認是有效的圖片或 PDF。","Cannot open the file. Select a valid image or PDF.","ファイルを開けません。有効な画像または PDF を選択してください。");
    internal static readonly string CropHint=Pick("在原圖拖曳選取要保留的區域","Drag to select the area to keep","ドラッグで残す範囲を選択");
    internal static readonly string CropError=Pick("範圍太小，請重新框選","Select a larger area","範囲を広げてください");
    internal static readonly string SavedLogo=Pick("已另存一張 ","Saved ","保存済み · ");

    internal static readonly string FullLogo=Pick("LOGO 滿版　每邊出血 ","Full bleed · Bleed per edge: ","ロゴ全面印刷 · 各辺の塗り足し ");
    internal static string Sheets(int n){
        return n.ToString()+Pick(" 張",n==1?" sheet":" sheets"," 枚");
    }
    internal static readonly string Queued=Pick("已送入 ","Queued on ","送信先：");
    internal static readonly string QueueCount=Pick(" 佇列，"," · ","　印刷枚数：");
    internal static readonly string CheckQueue=Pick("請先核對佇列再重印。\n","Check the print queue before reprinting.\n","再印刷の前に印刷キューをご確認ください。\n");
    internal static readonly string Logo=Pick("LOGO 列印","Print logo","ロゴ印刷");

    internal static readonly string Total=Pick("　共 "," · ","　合計 ");
    internal static readonly string Confirm=Pick("\n\n確認送印？","\n\nPrint now?","\n\n印刷しますか？");
    internal static readonly string ConfirmTitle=Pick("列印確認","Confirm printing","印刷の確認");
    internal static readonly string AutoTemplate=Pick("裁切範本  ·  自動","Crop · Auto","自動切り抜き");
    internal static readonly string Grid=Pick("格線  ","Grid  ","グリッド  ");
    internal static readonly string GridSizeError=Pick("每邊可設 1 到 6 格。","Set 1 to 6 rows and columns.","行数と列数は 1～6 で指定してください。");
    internal static readonly string GridRangeError=Pick("邊距與間距須在 0 至 45% 之間。","Margins and gaps must be 0–45%.","余白と間隔は 0～45% で指定してください。");
    internal static readonly string GridSpaceError=Pick("剩餘空間不足，請縮小邊距或間距。","Not enough room. Reduce margins or gaps.","余白または間隔を小さくしてください。");

    internal static readonly string SourceSizeError=Pick("原稿尺寸不足。","The source page is too small.","元のページが小さすぎます。");
    internal static readonly string TemplateTitle=Pick("裁切範本｜JC.WAAKU","Crop Layout｜JC.WAAKU","切り抜き設定｜JC.WAAKU");
    internal static readonly string Preview=Pick("預覽","Preview","プレビュー");
    internal static readonly string Template=Pick("裁切範本","Crop layout","切り抜き設定");
    internal static readonly string AutoMode=Pick("自動裁切 · 交貨便／全家","Auto · 7-ELEVEN / FamilyMart","自動 · 交貨便／ファミリーマート");
    internal static readonly string WholeMode=Pick("整頁  ·  一頁一張","Full page · One label per page","ページ全体 · 1 ページに 1 枚");
    internal static readonly string GridMode=Pick("格線  ·  自訂欄列","Grid · Custom rows and columns","グリッド · 行と列を指定");
    internal static readonly string Columns=Pick("欄數","Columns","列数");
    internal static readonly string Rows=Pick("列數","Rows","行数");
    internal static readonly string Left=Pick("左邊距 %","Left margin %","左余白 %");
    internal static readonly string Right=Pick("右邊距 %","Right margin %","右余白 %");
    internal static readonly string Top=Pick("上邊距 %","Top margin %","上余白 %");
    internal static readonly string Bottom=Pick("下邊距 %","Bottom margin %","下余白 %");
    internal static readonly string ColumnGap=Pick("欄間距 %","Column gap %","列間隔 %");
    internal static readonly string RowGap=Pick("列間距 %","Row gap %","行間隔 %");
    internal static readonly string RotateCells=Pick("橫向格子順時針轉正","Rotate wide cells clockwise","横長のセルを時計回りに回転");
    internal static readonly string Reapply=Pick("儲存並重新套用","Save and reapply","保存して再適用");
    internal static readonly string GridHint=Pick("版面示意  ·  將套用至所有頁面","Layout preview · Applies to all pages","レイアウト例 · 全ページに適用");

    internal static readonly string FirstPage=Pick("載入第一頁…","Loading page 1…","1 ページ目を読み込み中…");
    internal static readonly string GridReview=Pick("原稿第 1 頁  ·  套用後請逐張檢查","Page 1 · Check each label after applying","1 ページ目 · 適用後に各ラベルを確認");
    internal static readonly string GridUnavailable=Pick("無法讀取原稿，顯示版面示意","Page unavailable. Showing layout only.","原稿を読み込めないためレイアウト例を表示します。");
    internal static readonly string AutoCropHint=Pick("依外框、條碼特徵及虛線自動裁切。","Detect borders, barcodes and dashed lines.","外枠・バーコード・破線を検出して切り抜きます。");
    internal static readonly string PerPage=Pick("每頁 ","Labels per page: ","1 ページ ");
    internal static readonly string Order=Pick(" 張，先左後右。\n套用後會重設所有勾選，請取消空格。"," · Left to right.\nSelection resets. Uncheck blank cells."," 枚、左から右の順に配置します。\n選択はリセットされます。空欄は外してください。");
    internal static readonly string LabelNumber=Pick("第 {0:00} 張　原稿第 {1} 頁","Label {0:00} · Page {1}","ラベル {0:00} · 原稿 {1} ページ");
    internal static readonly string Cell=Pick("　格 "," · Cell ","　セル ");
    internal static readonly string Timeout=Pick("PDF 讀取逾時","PDF read timed out.","PDF の読み込みがタイムアウトしました。");
    internal static readonly string MissingPage=Pick("找不到指定的 PDF 頁面。","The PDF page was not found.","指定した PDF ページが見つかりません。");
    internal static readonly string InvalidPage=Pick("PDF 頁面大小無效。","Invalid PDF page size.","PDF のページサイズが無効です。");
    internal static readonly string BadRatio=Pick("PDF 頁面比例無法顯示。","Cannot display this PDF aspect ratio.","この PDF の縦横比では表示できません。");
    internal static readonly string NoBorder=Pick("找不到完整的標籤外框與碼區，請確認原始 PDF 版面。","No complete label border and code area found. Check the PDF layout.","配送ラベルの外枠とコードを検出できません。PDF のレイアウトをご確認ください。");
    internal static readonly string Truncated=Pick("有疑似被截斷的標籤，請重新儲存完整 PDF。","A label looks cut off. Save the complete PDF again.","ラベルが一部欠けています。PDF 全体を保存し直してください。");
    internal static readonly string BadPage=Pick("不支援此頁面比例。","Unsupported page aspect ratio.","このページの縦横比には対応していません。");
    internal static readonly string FilePage=Pick("，第 ",", page ","、第 ");
    internal static readonly string FileReason=Pick(" 頁：",": "," ページ：");
    internal static readonly string NoLabels=Pick("沒有可列印的寄件標籤。","No printable shipping labels found.","印刷できる配送ラベルがありません。");
    internal static readonly string CheckFirst=Pick("請先勾選標籤。","Select at least one label.","ラベルを選択してください。");

    internal static readonly string SelectInstalled=Pick("請先選擇已安裝的印表機。","Select an installed printer.","インストール済みのプリンターを選択してください。");
    internal static readonly string PaperChanged=Pick("驅動程式變更了紙張尺寸，已停止送印。","The printer driver changed the paper size. Printing stopped.","ドライバーが用紙サイズを変更したため、印刷を中止しました。");
    internal static readonly string NoDriver=Pick("驅動未提供 ","No printable area for ","印刷範囲を取得できません：");
    internal static readonly string DriverHint=Pick(" 的可列印區。請先在印表機設定新增相符的紙張，或改存 PDF。",". Add this paper size in printer settings or save as PDF.","。プリンターの設定で用紙サイズを追加するか、PDF に保存してください。");
    internal static readonly string NothingSelected=Pick("沒有選取標籤。","No labels selected.","ラベルが選択されていません。");
    internal static readonly string FileExists=Pick("檔案已存在，請更換檔名。","File already exists. Choose another name.","ファイルが既に存在します。別の名前を指定してください。");
    internal static readonly string Original=Pick("原色預覽","Original","元の色");
    internal static readonly string OpenError=Pick("開啟 LOGO 版面失敗：","Cannot open logo layout: ","ロゴ画面を開けません：");
    internal static readonly string OpenPdf=Pick("開啟標籤 PDF","Open label PDF","ラベル PDF を開く");
    internal static readonly string DropHint=Pick("也可直接拖入一份或多份 PDF","Or drop one or more PDF files here.","PDF をドラッグして追加（複数可）");
    internal static readonly string List=Pick("待印清單","Print queue","印刷リスト");
    internal static readonly string All=Pick("全選","All","全選択");
    internal static readonly string None=Pick("全不選","None","解除");
    internal static readonly string SelectPrinter=Pick("請選擇印表機","Select a printer","プリンターを選択");
    internal static readonly string PrintSelected=Pick("列印勾選","Print selected","選択して印刷");
    internal static readonly string Previous=Pick("上一張","Prev","前へ");
    internal static readonly string Next=Pick("下一張","Next","次へ");
    internal static readonly string PreviewLabel=Pick("逐張預覽","Label preview","ラベルプレビュー");
    internal static readonly string DropPdf=Pick("拖入 PDF 開始預覽\n\n交貨便和全家寄件單可自動裁切，其他版面請選「裁切範本」。","Drop a PDF to preview\n\n7-ELEVEN and FamilyMart labels are cropped automatically. For other formats, open Crop layout.","PDF をドロップしてプレビュー\n\n交貨便とファミリーマートの配送ラベルは自動で切り抜きます。その他の原稿は切り抜き設定で調整してください。");
    internal static readonly string SafePrint=Pick("開啟檔案只會預覽。按「列印」才會送到上方選定的印表機。","Opening a file only shows a preview. Click Print to send it to the selected printer.","ファイルを開くとプレビューが表示されます。印刷を押すと選択したプリンターへ送信します。");
    internal static readonly string SelectPdf=Pick("選擇標籤 PDF","Select label PDF","ラベル PDF を選択");
    internal static readonly string PdfFilter=Pick("PDF 服務單|*.pdf","Label PDF|*.pdf","ラベル PDF|*.pdf");
    internal static readonly string PaperStatus=Pick("紙張 ","Paper: ","用紙：");
    internal static readonly string CheckPaper=Pick("。已保留勾選，請核對預覽和實際裝紙。",". Selection kept. Check the preview and loaded paper.","。選択を保持しました。プレビューと用紙をご確認ください。");
    internal static readonly string PickPrinter=Pick("請先選印表機，或直接另存 PDF。","Select a printer or save as PDF.","プリンターを選択するか PDF に保存してください。");
    internal static readonly string PrinterError=Pick("無法列出印表機：","Cannot list printers: ","プリンターの一覧を取得できません：");
    internal static readonly string Selected=Pick("已勾選 ","Selected ","選択中 ");
    internal static readonly string PrintChecked=Pick("列印勾選的 ","Print ","印刷 ");
    internal static readonly string SourcePage=Pick("　原稿第 "," · Page ","　原稿 ");
    internal static readonly string Failed=Pick("未完成，請檢查訊息。","Action failed. See message for details.","処理が完了しませんでした。メッセージをご確認ください。");
    internal static readonly string Shipping=Pick("寄件標籤","Shipping labels","配送ラベル");
    internal static readonly string PdfOnly=Pick("請選擇 PDF 檔案。","Select a PDF file.","PDF ファイルを選択してください。");
    internal static readonly string LoadingLabels=Pick("正在讀取服務單…","Reading labels…","ラベルを読み込み中…");
    internal static readonly string Scanning=Pick("正在逐頁辨識虛線及單據外框…","Detecting dashed lines and label borders…","破線とラベルの外枠を検出中…");
    internal static readonly string Splitting=Pick("正在依範本分割各頁…","Splitting pages using the layout…","設定に従ってページを分割中…");
    internal static readonly string Detected=Pick("已辨識 ","Labels found: ","検出数：");
    internal static readonly string SelectHint=Pick(" 張。點列預覽，空白鍵切換勾選。列印及 PDF 維持白底黑字。",". Click to preview, Space to toggle. Prints and PDFs use black on white."," 枚。クリックで表示、スペースで選択。印刷と PDF は白地に黒です。");

    internal static readonly string Retry=Pick("請重新選擇檔案","Select the file again.","ファイルを選び直してください。");
    internal static readonly string SaveLabels=Pick("另存標籤 PDF","Save labels as PDF","ラベル PDF を保存");
    internal static readonly string Creating=Pick("正在製作標籤 PDF…","Creating label PDF…","ラベル PDF を作成中…");
    internal static readonly string SavedCount=Pick("已另存 ","Labels saved: ","保存済み：");
    internal static readonly string SavedName=Pick(" 張：", " · "," 枚：");
    internal static readonly string Sending=Pick("正在送往 ","Sending to ","送信中：");
    internal static readonly string Sent=Pick("已交給 ","Sent to ","送信先：");
    internal static readonly string QueueTotal=Pick(" 佇列，共 ", " · Sheets: ","　合計 ");
    internal static readonly string Cleared=Pick(" 張。已清除勾選，避免重印。",". Selection cleared to prevent duplicates."," 枚。重複印刷を防ぐため選択を解除しました。");
    internal static readonly string Unconfirmed=Pick("列印未確認。重印前請先查看印表機佇列。\n","Printing not confirmed. Check the print queue before trying again.\n","印刷を確認できませんでした。再印刷の前に印刷キューをご確認ください。\n");

    internal static readonly string FieldError=Pick("此驅動沒有提供所選列印欄位，請改選「跟隨驅動」。","The driver does not support this option. Select Driver default.","ドライバーが対応していません。「ドライバー設定」を選択してください。");
    internal static readonly string D520Error=Pick("請選擇 D520 藍牙印表機或跟隨驅動。","Select the D520 Bluetooth printer or use Driver default.","D520 Bluetooth プリンターまたは「ドライバー設定」を選択してください。");
    internal static readonly string OtherLogo=Pick("另一筆 LOGO 正在處理。","Another logo job is in progress.","別のロゴを印刷中です。");
    internal static readonly string QueueBusy=Pick("請等 D520 佇列清空後再印 LOGO。","Wait for the D520 print queue to empty before printing the logo.","D520 の印刷キューが空になってからロゴを印刷してください。");
    internal static readonly string DriverRejected=Pick("驅動未接受指定速度或濃度，未送印。請選「跟隨驅動」。","The driver rejected the speed or density. Nothing was sent. Select Driver default.","速度または濃度が拒否されました。印刷は送信されていません。「ドライバー設定」を選択してください。");
    internal static readonly string RestoreFailed=Pick("未能確認 D520 設定復原，請先檢查列印佇列與驅動設定，不要重送。","D520 settings may not have been restored. Check the queue and driver settings. Do not resend.","D520 の設定が元に戻ったか確認できません。再送せず、印刷キューとドライバー設定をご確認ください。");
    internal static readonly string SizeFormat=Pick("請檢查尺寸範圍及小數位數。","Check the size and decimal places.","サイズの範囲と小数点以下の桁数を確認してください。");
    internal static readonly string SizeRange=Pick("寬、高各為 5 到 500 mm。","Width and height must each be 5–500 mm.","幅と高さはそれぞれ 5～500 mm です。");
    internal static readonly string MarginError=Pick("留白過大，請至少保留 1 mm 內容。","Reduce margins to leave at least 1 mm for content.","余白を小さくして印刷領域を 1 mm 以上確保してください。");

    internal static readonly string Landscape=Pick("橫式","Landscape","横向き");
    internal static readonly string Portrait=Pick("直式","Portrait","縦向き");
    internal static readonly string Square=Pick("正方形","Square","正方形");
    internal static readonly string Margin=Pick("  ·  留白 "," · Margin "," · 余白 ");
    internal static readonly string Mismatch=Pick("圖案與紙張尺寸不同，請重新預覽。","Artwork no longer matches the paper. Preview again.","図柄と用紙のサイズが異なります。プレビューを更新してください。");
    internal static readonly string SizeTitle=Pick("列印尺寸｜JC.WAAKU","Paper Size｜JC.WAAKU","用紙サイズ｜JC.WAAKU");

    internal static readonly string Units=Pick("英吋 / 公釐","Inches / mm","インチ / mm");
    internal static readonly string RecentSizes=Pick("最近使用與其他紙張…","Recent and other sizes…","最近使った用紙・その他…");
    internal static readonly string Recent=Pick("最近   ","Recent  ","履歴  ");
    internal static readonly string RecentMargin=Pick("   留白 "," · Margin ","　余白 ");
    internal static readonly string Width=Pick("寬度","Width","幅");
    internal static readonly string Height=Pick("高度","Height","高さ");
    internal static readonly string Swap=Pick("交換寬高","Swap width and height","幅と高さを入れ替え");
    internal static readonly string Margins=Pick("四邊留白","Margins","四辺の余白");
    internal static readonly string Rotate=Pick("自動旋轉標籤","Auto-rotate labels","ラベルを自動回転");
    internal static readonly string LogoAngle=Pick("沿用 LOGO 角度","Use logo angle","ロゴの角度を使用");
    internal static readonly string CropAngle=Pick("沿用裁切方向","Use crop angle","切り抜き方向を使用");
    internal static readonly string IgnoreMargins=Pick("LOGO 自動鋪滿會忽略四邊留白。","Logo auto fill ignores margins.","全面印刷では余白設定を無視します。");
    internal static readonly string PaperShared=Pick("標籤與 LOGO 共用紙張。","Labels and logos share paper size.","ロゴとラベルは用紙サイズを共有します。");
    internal static readonly string Defaults=Pick("恢復預設","Defaults","初期設定");
    internal static readonly string ApplySize=Pick("套用尺寸","Apply","適用");
    internal static readonly string SizeError=Pick("無法儲存尺寸","Cannot save paper size","サイズを保存できません");
    internal static readonly string Diagram=Pick("示意圖  ·  虛線內為可排版範圍","Dashed line = layout area","破線の内側がレイアウト範囲です。");
    internal static readonly string WidthTip=Pick("右側有白邊，可試著將寬度加大 3～5 mm。\n紙張尺寸會同步套用至標籤。","White strip on the right? Add 3–5 mm to the width. Labels use this size too.","右側に余白が残る場合は幅を 3～5 mm 拡大してください。ラベルにも適用されます。");
    internal static readonly string Turn=Pick("旋轉 90°  ·  ","Rotate 90° · ","90° 回転 · ");
    internal static readonly string BarcodeHint=Pick("等比例置中，請核對條碼大小。","Centered to fit. Check barcode size.","縦横比を維持して中央に配置。バーコードのサイズをご確認ください。");

    internal static readonly string Dark=Pick("深色","Dark","ダーク");
    internal static readonly string Light=Pick("淺色","Light","ライト");
    internal static readonly string LinkError=Pick("無法開啟連結","Could not open link.","リンクを開けません。");
    internal static readonly string Close=Pick("關閉視窗","Close window","ウィンドウを閉じる");
    internal static readonly string CloseHint=Pick("關閉目前視窗 (Alt+F4)","Close this window (Alt+F4)","ウィンドウを閉じる (Alt+F4)");
    internal static readonly string Minimize=Pick("最小化","Minimize","最小化");
    internal static readonly string Restore=Pick("還原","Restore","元に戻す");
    internal static readonly string Maximize=Pick("最大化","Maximize","最大化");
    internal static readonly string CloseMenu=Pick("關閉    Alt+F4","Close    Alt+F4","閉じる    Alt+F4");
}
