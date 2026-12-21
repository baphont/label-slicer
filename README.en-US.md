# JCW-Label | Crop and print shipping labels

JCW-Label automatically crops individual labels from Taiwan 7-ELEVEN 交貨便 and FamilyMart shipping PDFs. On supported FamilyMart labels, it enlarges the QR code in the upper right when there is enough space. You can print the selected labels on a label printer, set up a custom grid for other layouts, or arrange and print a logo.

[繁體中文（台灣）](README.md) · **English (US)** · [日本語](README.ja-JP.md)

<img src="assets/jc-work.svg" alt="JC.WAAKU" width="175">

## Download and start

The stable download is 1.4.4.1 for 7-ELEVEN labels. FamilyMart support described below is part of the unreleased 1.4.5 development version.

Windows x64 · v1.4.4.1　·　[JCW-Label.exe](https://github.com/baphont/label-slicer/releases/download/v1.4.4.1/JCW-Label.exe)　·　[SHA-256](https://github.com/baphont/label-slicer/blob/v1.4.4.1/downloads/SHA256SUMS.txt)　·　[Download source ZIP](https://github.com/baphont/label-slicer/archive/refs/tags/v1.4.4.1.zip)

Run the EXE on Windows 10 or 11 x64 without installing it. Direct printing requires a printer driver. Check that the default 4 × 6 in (101.6 × 152.4 mm) matches the loaded stock.

At startup, the app uses your Windows display language. It supports Traditional Chinese, English and Japanese. Other languages default to English.

## Interface font

[WAAKU Fold](fonts/README.md) SemiBold 600 is bundled with the app. It works offline without a separate font installation. Keep the copyright notice and [SIL OFL 1.1 license](fonts/OFL.txt) with the font when redistributing it.

## Window controls

Drag the empty space at the top to move the window. Double-click there to maximize or restore it, or right-click for the window menu. Use × to close the app and the buttons at the bottom left to change themes.

| Dark · Original | Light · Hojicha |
| --- | --- |
| ![JCW-Label dark](docs/en-US/preview.png) | ![JCW-Label light](docs/en-US/light.png) |

[Compact window](docs/en-US/compact.png)

## Change paper size

Click the **paper size** in the top bar, select a size on the left, and check the preview on the right. **Apply** keeps your list and selections. Labels and logos share the paper size. Logo auto fill ignores the saved margins until you turn it off.

![4 × 6 in paper with 2 mm margins](docs/en-US/paper.png)

- **Presets** include 4 × 6, 4 × 4, 4 × 3, 3 × 2, 2 × 1.5, and 2 × 1 in. The menu lists 12 more sizes and up to six recent choices. **Defaults** restores 4 × 6 in with zero margins.
- **Custom sizes** accept 0.197–19.685 in per side with up to three decimal places. The arrows step by ⅛ in. Press ⇄ to swap width and height. The preview converts inches to mm at 25.4 mm per inch. Margins and logo bleed stay in mm.
- **Upgrading** replaces the old 100 × 150 mm default with 4 × 6 in (101.6 × 152.4 mm). If you still use the old stock, select the saved original from recent sizes. Other custom dimensions keep their exact values.
- **Auto rotation** turns artwork 90° clockwise when the orientation differs from the paper. You can disable it. Rotation set in the crop layout takes precedence. Labels stay centered and retain their aspect ratio. Paper settings affect output only.
- **Printing** works best with the loaded paper size selected in the driver. Add an unsupported size in the driver or save a PDF. Direct label printing scales the page to fit the printable area. Test barcode readability on a sample before printing a batch on smaller stock.

## Crop layouts

| Source | Mode | Behavior |
| --- | --- | --- |
| Taiwan 7-ELEVEN 交貨便 shipping sheets | Auto | Looks for dashed borders, code areas, and spacing. Stops if a label appears cut off. |
| Taiwan FamilyMart shipping sheets | Auto | Separates labels by their borders. On supported layouts the heading and note move left and the QR code in the upper right is enlarged. |
| One label per page | Full page | Centers the page and can trim excess white space. |
| Other regularly spaced labels | Grid | Choose 1–6 rows and columns, outside margins, and gaps. Check the first-page guides before applying. |

**FamilyMart labels**　Select 4 × 6 in paper with a 0 mm margin. On supported layouts the app leaves about 3 mm at the edges and enlarges a 49 × 49 QR code to about 36.8 mm. At 203 dpi with the full sheet printable, each module spans six dots. The lower barcode stays in its own area. If text is in the way, the layout is uncertain, the QR comparison fails or paper settings differ, the original crop is used. Test a print before use. Scanning at a store has not been verified.

![2 × 2 grid on the original sheet](docs/en-US/grid.png)

Horizontal margins and gaps use the page width. Vertical values use the page height. Applying a grid selects every cell again, from left to right and top to bottom. **Uncheck blank cells on the last page.** Process different layouts separately. You can rotate landscape labels clockwise.

## Preview and output

1. Drop PDFs into the app. Select a row to preview it and press Space to toggle the checkbox. **Original** affects only the screen preview.
2. Check the number of labels, crop boundaries, and clear space around barcodes. FamilyMart QR data is compared locally before and after enlargement. The app does not check shipment validity with the carrier.
3. **Save PDF** exports the checked items in list order as grayscale raster pages at up to 16 pixels per mm, capped at 4,096 pixels on the long side. Choose a new filename. When printing from a PDF reader, select actual size.
4. For direct printing, install the driver and verify the paper, printer, and quantity. Checkmarks clear once the queue accepts the job. If the driver reports an error, check the queue before trying again.

**Reprint selected labels**　All labels are checked when you open a PDF. Click **None**, select the labels to reprint and confirm the count before printing.

## Print Logo

Load an image or choose one PDF page. Crop, pan, zoom, rotate, invert the image, adjust the black-and-white threshold, fill the page, or export a PDF. Filling the page can crop the edges. Keep the required quiet zones around barcodes. The included sample shows a generic box.

| Dark · Original | Light · Hojicha |
| --- | --- |
| ![LOGO dark](docs/en-US/logo-dark.png) | ![LOGO light](docs/en-US/logo-light.png) |

**Auto fill** replaces zoom with **Bleed**. The default is 1.0 mm per edge, adjustable from 0 to 3 mm. Drag to choose what stays on the paper. The preview and PDF show the trimmed page. Direct printing sends extra artwork beyond the edges so the driver can clip it.

If the original image has a white border, remove it with **Crop**. If the printed logo still has a white strip on the right, try setting the paper width **3–5 mm wider** than the physical sheet. This is the total increase in width, separate from per-edge bleed. Paper size is shared with shipping labels. A printer’s nonprintable area may still leave a margin.

D520 speed and density controls require the matching Bluetooth driver and use its defaults unless overridden. The app tries to restore overridden settings after printing. Avoid sending other jobs during that time. Other printers use their driver settings.

## Local data

The app processes files locally and has no order account, customer database, or automatic upload. The footer logo opens the JC.WAAKU website when clicked.

Settings are stored under `%LOCALAPPDATA%\jc.work\LabelSlicer\`. The `paper.xml` file stores recent sizes, `layout.xml` stores the crop layout, and `artwork.xml` may contain the last image and printer name. Keep these files private. To reset a setting, close the app and move the corresponding file out of that folder.

## Build and test

Use Windows PowerShell 5.1 or PowerShell 7 on 64-bit Windows with .NET Framework 4.8 and the built-in Windows PDF and printing components. The first build downloads ZXing.Net 0.16.11 from NuGet, checks its SHA-256 and embeds it in the EXE for offline use. See the [Apache 2.0 license](ZXing-LICENSE.txt).

```powershell
.\build.ps1 -Test
.\out\JCW-Label.exe --export input.pdf output.pdf
.\out\JCW-Label.exe --export input.pdf label.pdf --in 2.125 1.375
.\out\JCW-Label.exe --export input.pdf wide.pdf 60 40
Get-FileHash .\out\JCW-Label.exe -Algorithm SHA256
```

`--export` always uses automatic detection and ignores GUI settings. The default is 4 × 6 in. Use `--in width height` for inches. Two numbers without a flag still specify width and height in mm. Use a period for decimals. Exit codes are 0 for success, 1 for conversion failure, and 2 for incomplete arguments.

Tests generate synthetic PDFs and previews under `out`. They query the D520 paper settings if its driver is installed. No print jobs are sent. Test margins, barcode readability, and speed on your own hardware.

The executable is unsigned. Check the download against the published SHA-256. A local build may have a different hash.

## License

Code and documentation use the [MIT license](LICENSE). The [app icon](assets/NOTICE.md) retains its brand rights. You can remove `assets/app.png` before building. This is an independent project. 交貨便, 7-ELEVEN, FamilyMart, and printer names identify compatible formats and devices.

[JC.WAAKU](https://link.jc-factory.net/)
