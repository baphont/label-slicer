using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;

class Tests {
    static int passed;
    static void Check(bool condition,string name){
        if(!condition)throw new Exception(name);
        Console.WriteLine("OK  "+name);passed++;
    }
    static void Fails<T>(Action action,string name) where T:Exception{
        try{action();}catch(T){Check(true,name);return;}
        throw new Exception(name);
    }
    // Deliberately synthetic. The alternating bars are not shipping barcodes.
    static void Box(Graphics g,int x,int y,int number){
        using(var cuts=new Pen(Color.Black,2)){
            cuts.DashPattern=new float[]{5,5};
            g.DrawRectangle(cuts,x-18,y-18,636,936);
        }
        g.DrawRectangle(Pens.Black,x,y,600,900);
        using(var p=new Pen(Color.Black,4))g.DrawRectangle(p,x,y,600,900);
        using(var title=new Font("Segoe UI",38,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var large=new Font("Segoe UI",136,FontStyle.Bold,GraphicsUnit.Pixel)){
            g.DrawString("SAMPLE    /    DO NOT SHIP",title,Brushes.Black,x+22,y+15);
            for(int j=0;j<24;j++)g.FillRectangle(Brushes.Black,x+127+j*15,y+120,6,150);
            g.DrawLine(Pens.Black,x+20,y+340,x+580,y+340);
            g.DrawString(number.ToString("00"),large,Brushes.Black,x+38,y+350);
            g.DrawString("TEST PARCEL",title,Brushes.Black,x+52,y+540);
            g.DrawLine(Pens.Black,x+20,y+650,x+580,y+650);
            g.DrawString("DEMO LABEL",title,Brushes.Black,x+50,y+716);
        }
    }
    static Slip Sample(int number){
        using(var b=new Bitmap(1600,2400))
        using(var g=Graphics.FromImage(b))
        using(var m=new MemoryStream()){
            g.Clear(Color.White);
            for(int i=0;i<4;i++)Box(g,100+800*(i%2),150+1200*(i/2),number+i);
            b.Save(m,ImageFormat.Png);return new Slip{Png=m.ToArray(),No=number,Page=1,FileName="sample.pdf"};
        }
    }
    static void Capture(Form window,string path){
        window.StartPosition=FormStartPosition.Manual;
        window.Location=new Point(-20000,-20000);
        window.ShowInTaskbar=false;window.Opacity=0;window.Show();Application.DoEvents();window.Refresh();
        var frame=(WindowFrame)window;
        Check(frame.HasClientFrame(),"native caption removed: "+Path.GetFileName(path));
        var close=frame.CloseButton;
        Check(close.Parent.ClientRectangle.Contains(close.Bounds) && !close.Parent.Controls.Cast<Control>().Any(c=>c!=close&&c.Visible&&c.Bounds.IntersectsWith(close.Bounds)),"X clear of toolbar controls: "+Path.GetFileName(path));
        using(var b=new Bitmap(window.ClientSize.Width,window.ClientSize.Height)){
            using(var holder=new Bitmap(window.Width,window.Height)){
                window.DrawToBitmap(holder,new Rectangle(Point.Empty,window.Size));
                int pad=(window.Width-window.ClientSize.Width)/2;
                using(var g=Graphics.FromImage(b))g.DrawImageUnscaled(holder,-pad,-(window.Height-b.Height-pad));
            }
            var palette=new HashSet<int>();
            for(int y=0;y<b.Height;y+=9)for(int x=0;x<b.Width;x+=9)palette.Add(b.GetPixel(x,y).ToArgb());
            Check(palette.Count>12,"rendered "+Path.GetFileName(path));
            b.Save(path,ImageFormat.Png);
        }
    }
    static T Get<T>(object o,string name){
        return (T)o.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(o);
    }
    static bool DarkEdges(Bitmap im){
        int x=im.Width-1,y=im.Height-1;
        for(int i=0;i<=x;i++)if(im.GetPixel(i,0).G>=128||im.GetPixel(i,y).G>=128)return false;
        for(int j=0;j<=y;j++)if(im.GetPixel(0,j).G>=128||im.GetPixel(x,j).G>=128)return false;
        return true;
    }
    static void FullLogo(string dir){
        var stock=new Stock{Width=102,Height=152,Margin=2};
        var model=new Artwork{Angle=90,AutoFill=true};
        var area=new RectangleF(0,0,400,600);
        var bounds=new Size(401,598);
        using(var src=new Bitmap(4096,2731)){
            using(var g=Graphics.FromImage(src))g.Clear(Color.Black);
            var slip=model.Make(src,stock);
            using(var raster=stock.Render(slip))Check(DarkEdges(raster),"rotated edge coverage, 102 x 152");
            var pdf=Path.Combine(dir,"solid-logo.pdf");
            Output.Save(pdf,new List<Slip>{slip},stock);
            using(var page=Task.Run(()=>{int n;return Reader.LogoPage(pdf,1,false,out n);}).GetAwaiter().GetResult())
                Check(DarkEdges(page),"PDF edges after decoding");
            var full=model.MakeForPrint(src,stock);
            using(var im=full.Image()){
                var target=Output.PrintTarget(full,im.Size,bounds,area);
                Check(full.EdgePixels==new Size(16,16)&&target.Right>=404&&target.Bottom>=603.9f&&target.Left<=-3.9f,"one mm overscan at D520 driver bounds");
            }
            using(var sim=new Bitmap(812,1218)){
                using(var g=Graphics.FromImage(sim)){
                    g.Clear(Color.White);g.ScaleTransform(2.03f,2.03f);
                    Output.DrawPage(g,full,stock,bounds,area);
                }
                Check(DarkEdges(sim),"every edge covered at 203 dpi");
            }
            using(var canvas=new LogoCanvas{Paper=stock,Model=model,White=true,Size=new Size(542,574)})
            using(var preview=new Bitmap(canvas.Width,canvas.Height)){
                canvas.Replace(new Bitmap(src));canvas.DrawToBitmap(preview,canvas.ClientRectangle);
                using(var part=preview.Clone(Rectangle.Round(canvas.Area()),PixelFormat.Format32bppArgb))
                    Check(DarkEdges(part),"LOGO white preview has no right stripe");
            }
            model.AutoFill=false;
            var manual=model.MakeForPrint(src,stock);
            using(var page=stock.Render(manual))Check(!manual.FullBleed && stock.Margin==2 && page.GetPixel(20,50).G==255,"manual LOGO retains margin");
            Check(Output.PrintTarget(new Slip(),stock.Pixels,bounds,area)==Stock.Fit(stock.Pixels,area),"shipping labels keep fit");
        }
        var small=new Stock{Width=60,Height=40,Margin=2};
        using(var src=new Bitmap(120,80)){
            using(var g=Graphics.FromImage(src))g.Clear(Color.Black);
            foreach(var angle in new[]{0,90,31,-90})foreach(var edge in new[]{0m,1m}){
                var art=new Artwork{AutoFill=true,Angle=angle,Bleed=edge};
                art.Pan(src,new RectangleF(Point.Empty,small.Pixels),0,0,10000,-10000,small);
                using(var result=art.Make(src,small).Image())Check(DarkEdges(result),"extreme drag, angle "+angle+" bleed "+edge);
            }
        }
    }
    [STAThread] static int Main(){
        try{
            EmbeddedQr.Register();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-"+Guid.NewGuid().ToString("N").Substring(0,8));
            Directory.CreateDirectory(dir);Identity.TestHome=dir;
            return Run(dir);
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    // Do not let the JIT initialize the theme from a real profile before TestHome is set.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int Run(string dir){
            Console.WriteLine("UI: "+Ui.Locale);
            Check(Ui.Resolve("zh-Hant-TW")=="zh-TW" && Ui.Resolve("ja")=="ja-JP" &&
                  Ui.Resolve("en_GB")=="en-US" && Ui.Resolve("fr-FR")=="en-US","display language resolution");
            Check(Ui.All==(Ui.Locale=="zh-TW"?"全選":Ui.Locale=="ja-JP"?"全選択":"All"),"localized label");
            Check(Ui.ImageFilter.Split('|').Length==6 && Ui.PdfFilter.EndsWith("|*.pdf"),"localized file filters");
            var input=Path.Combine(dir,"sample.pdf");
            var output=Path.Combine(dir,"result.pdf");
            Output.Save(input,new List<Slip>{Sample(1),Sample(5)},new Stock{Width=100,Height=150});
            Fails<IOException>(()=>Output.Save(input,new List<Slip>{Sample(1)}),"existing files protected");
            var grid=new Layout{Auto=false,Columns=2,Rows=2,Left=5,Top=5,Right=5,Bottom=5,GapX=10,GapY=10};
            var boxes=grid.Boxes(new Size(1000,1000)).ToArray();
            Check(boxes.Length==4 && boxes[0]==new Rectangle(50,50,400,400) &&
                boxes[3]==new Rectangle(550,550,400,400),"grid coordinates and gutters");
            Fails<InvalidDataException>(()=>new Layout{Columns=6,GapX=40}.Validate(),"invalid spacing rejected");
            grid.Save(Identity.Settings("layout.xml"));
            Check(Layout.Load().GapX==10 && !Layout.Load().Auto,"standalone settings round trip");
            new Layout().Save(Identity.Settings("layout.xml"));
            using(var blank=new Bitmap(480,720))using(var g=Graphics.FromImage(blank)){
                g.Clear(Color.White);Check(new Reader().Scan(blank).Count==0,"blank page");
                g.FillRectangle(Brushes.Black,50,40,100,30);
                Fails<InvalidDataException>(()=>new Reader().Scan(blank),"unrecognized content rejected");
            }
            using(var partial=new Bitmap(1600,1200))using(var g=Graphics.FromImage(partial)){
                g.Clear(Color.White);Box(g,100,150,1);Box(g,900,550,2);
                Fails<InvalidDataException>(()=>new Reader().Scan(partial),"truncated second label blocked");
            }
            var slips=Task.Run(()=>Reader.Read(new[]{input,input})).GetAwaiter().GetResult();
            Check(slips.Count==8 && slips[4].Page==2 && slips[7].No==8,"two pages, eight labels, duplicate input ignored");
            using(var im=slips[0].Image()){
                Check(im.Width==1600&&im.Height==2400,"output pixel size");
                var hits=Enumerable.Range(0,200).Where(x=>im.GetPixel(x,1100).G<100).ToArray();
                Check(hits.Length>0 && hits[0]>25 && hits[0]<80,"dashed cut kept outside");
            }
            Check(slips.All(s=>s.FamilyDots==null),"center-code labels unchanged");
            FamilyTests.Run(dir,slips[0],Check);
            var subset=new List<Slip>{slips[1],slips[6]};
            Output.Save(output,subset);
            string pdf=Encoding.ASCII.GetString(File.ReadAllBytes(output));
            Check(pdf.Contains("/Count 2 ") && pdf.Split(new[]{"/MediaBox [0 0 288 432]"},StringSplitOptions.None).Length==3,"4 x 6 in MediaBox on every selected page");
            var custom=new Stock{Width=60,Height=40,Margin=2};
            var inch=Stock.Inches(4,6);
            Check(new Stock().Title=="4 × 6″ / 101.6 × 152.4 mm" && inch.Title==new Stock().Title,"inch default and exact conversion");
            var all=Stock.Presets().Concat(Stock.OtherSizes()).ToList();
            Check(Stock.Presets().Length==6 && all.Select(p=>p.FilePart).Distinct().Count()==18,"18 distinct inch sizes");
            foreach(var p in all){
                p.Validate();
                Check(Stock.Inches(Stock.ToInches(p.Width),Stock.ToInches(p.Height)).Title==p.Title,"inch round trip "+p.Title);
            }
            bool flip;
            var exactPaper=new System.Drawing.Printing.PaperSize("exact",400,600);
            Check(inch.Select(new[]{new System.Drawing.Printing.PaperSize("near",401,599),exactPaper},out flip)==exactPaper && !flip,"prefer exact 4 x 6 over similar driver size");
            var frac=Stock.Inches(2.125m,1.375m);
            Check(frac.MetricText=="53.975 × 34.925 mm" && frac.FilePart=="53.975x34.925mm","fractional stock without rounding");
            string fractional=Path.Combine(dir,"fractional.pdf");
            Output.Save(fractional,subset,frac);
            Check(Encoding.ASCII.GetString(File.ReadAllBytes(fractional)).Contains("/MediaBox [0 0 153 99]"),"fractional MediaBox");

            Check(inch.PrintSize==new Size(400,600) && Stock.Points(inch.Width)=="288" && Stock.Points(inch.Height)=="432","4 x 6 in is distinct from metric");
            Check(custom.MetricText=="60 × 40 mm" && custom.FilePart=="60x40mm" && custom.Pixels==new Size(960,640),"custom paper size and name");
            Check(new Stock{Width=500,Height=500}.Pixels.Width==4096,"bounded large raster");
            Fails<InvalidDataException>(()=>new Stock{Width=0}.Validate(),"reject zero width");
            Fails<InvalidDataException>(()=>new Stock{Width=30,Margin=15}.Validate(),"reject margins covering label");
            Fails<InvalidDataException>(()=>new Stock{Height=33.12345m}.Validate(),"reject hidden precision");
            Check(custom.ShouldRotate(new Size(400,500)) && !custom.ShouldRotate(new Size(500,400)),"rotate only for better fit");
            var center=Stock.Fit(new Size(300,300),new RectangleF(0,0,960,640));
            Check(center.Width==center.Height && Math.Abs(center.X-160)<.01,"square code aspect preserved");
            using(var preview=custom.Render(slips[0])){
                var ink=Enumerable.Range(0,preview.Height).Where(y=>preview.GetPixel(480,y).G<128).ToArray();
                Check(preview.Size==custom.Pixels && ink.First()>=32 && ink.Last()<608,"rotated content respects both margins");
            }
            var fakePaper=new System.Drawing.Printing.PaperSize("portrait",157,236);
            bool landscape;
            Check(custom.Select(new[]{fakePaper},out landscape)==fakePaper && landscape,"driver rotation when only transposed size exists");
            Check(custom.Select(new[]{fakePaper,new System.Drawing.Printing.PaperSize("wide",236,157)},out landscape).PaperName=="wide" && !landscape,"prefer native wide stock");
            Check(!custom.Matches(new Size(394,591))&&custom.Matches(new Size(236,157)),"reject fallback to default stock");
            var customPdf=Path.Combine(dir,"wide.pdf");
            Output.Save(customPdf,subset,custom);
            string pdfWide=Encoding.ASCII.GetString(File.ReadAllBytes(customPdf));
            Check(pdfWide.Split(new[]{"/MediaBox [0 0 170.07874 113.385827]"},StringSplitOptions.None).Length==3 &&
                pdfWide.Contains("/Width 960 /Height 640") && pdfWide.Contains("170.07874 0 0 113.385827 0 0 cm"),"custom dimensions and placement on all PDF pages");
            int count=0;
            using(var widePage=Task.Run(()=>Reader.LogoPage(customPdf,1,true,out count)).GetAwaiter().GetResult()){
                Check(count==2 && Math.Abs((double)widePage.Width/widePage.Height-1.5)<.003,"Windows PDF renderer verifies landscape aspect");
            }
            File.WriteAllText(Identity.Settings("paper.xml"),"<ArrayOfStock><Stock><Width>100</Width><Height>150</Height></Stock></ArrayOfStock>");
            Check(Stock.Load().Title==inch.Title && Stock.History()[0].Width==100,"old default upgraded, exact original available in history");
            Stock.History()[0].Save();
            Check(Stock.Load().Width==100,"explicitly reselected metric profile persists");
            File.WriteAllText(Identity.Settings("paper.xml"),"<bad/>");
            inch.Save();custom.Save();custom.Save();
            Check(Stock.Load().Margin==2 && Stock.History().Count==2 && Stock.History()[1].Width==101.6m,"recent paper, decimal persistence and deduplication");
            File.WriteAllText(Identity.Settings("paper.xml"),"<bad/>");
            Check(Stock.Load().Title==inch.Title,"invalid profile falls back to default");
            inch.Save();
            using(var editor=new StockEditor(custom,slips[0],null,null)){
                var swap=editor.Controls.OfType<Button>().Single(b=>b.AccessibleName==Ui.Swap);
                var wide=Get<NumericUpDown>(editor,"wide");var tall=Get<NumericUpDown>(editor,"tall");
                var pad=Get<NumericUpDown>(editor,"pad");
                Check(wide.DecimalPlaces==3 && wide.Increment==.125m && pad.DecimalPlaces==1,"inch input, millimeter margin");
                pad.Value=3;
                Check(editor.Result.Width==60 && editor.Result.Height==40,"legacy stock survives margin change");
                pad.Value=2;
                Capture(editor,Path.Combine(dir,"legacy-paper.png"));
                swap.PerformClick();Check(editor.Result.Width==40 && editor.Result.Height==60,"swap paper width and height");
                swap.PerformClick();Check(editor.Result.FilePart==custom.FilePart,"repeated swap keeps exact metric stock");
                editor.Controls.OfType<Button>().Single(b=>b.AccessibleName==inch.Title).PerformClick();
                Check(editor.Result.Margin==2 && editor.Result.Title==inch.Title,"preset preserves chosen margin");
                Capture(editor,Path.Combine(dir,"paper.png"));
                wide.Focus();wide.Text=2.125m.ToString();
                Check(editor.Result.Width==53.975m,"typed inches update preview before focus leaves");
                tall.Focus();tall.Value=1.375m;
                Check(editor.Result.Title==frac.Title && Get<Label>(editor,"summary").Text.Contains(frac.MetricText),"custom inches in summary");
                swap.PerformClick();Check(editor.Result.Width==34.925m && editor.Result.Height==53.975m,"inch swap");
                pad.Value=22;
                Check(!Get<Button>(editor,"apply").Enabled,"invalid margin disables apply");
                editor.Controls.OfType<Button>().Single(b=>b.Text==Ui.Defaults).PerformClick();
                Check(editor.Result.Title==inch.Title && editor.Result.Margin==0 && Get<Button>(editor,"apply").Enabled,"one click reset");
                editor.Controls.OfType<Button>().Single(b=>b.AccessibleName==Stock.Inches(2,1.5m).Title).PerformClick();
                Check(editor.Result.Width==50.8m && editor.Result.Height==38.1m,"one click preset");
                var recent=Get<ComboBox>(editor,"recent");
                recent.SelectedIndex=recent.Items.IndexOf(Stock.Inches(2.25m,1.25m).Title);
                Check(editor.Result.Width==57.15m && editor.Result.Height==31.75m,"additional sizes");
                wide.Value=19.685m;tall.Value=18.999m;
                Capture(editor,Path.Combine(dir,"long-paper.png"));
            }
            Check(Stock.Load().Title==inch.Title,"cancel leaves saved paper unchanged");
            using(var picked=Task.Run(()=>Reader.LogoPage(output,2,true,out count)).GetAwaiter().GetResult()){
                Check(count==2 && picked.Height>=4094,"independent LOGO PDF page 2");
            }
            Fails<InvalidDataException>(()=>Task.Run(()=>Reader.LogoPage(output,3,true,out count)).GetAwaiter().GetResult(),"invalid PDF page");
            var manual=Task.Run(()=>Reader.Read(new[]{input},grid)).GetAwaiter().GetResult();
            Check(manual.Count==8 && manual[3].Cell==4 && manual[4].Cell==1,"grid order across pages");
            var single=new Layout{Auto=false,Columns=1,Rows=1};
            Check(Task.Run(()=>Reader.Read(new[]{input},single)).GetAwaiter().GetResult().Count==2,"single page mode");
            using(var picker=new LogoPdfPicker(input)){
                Capture(picker,Path.Combine(dir,"picker.png"));
                picker.CloseButton.PerformClick();
                Check(picker.IsDisposed,"X closes page picker");
            }
            FullLogo(dir);
            string png=Path.Combine(dir,"sample.png");
            using(var sample=Identity.Sample())sample.Save(png,ImageFormat.Png);
            var art=new Artwork{Picture=Artwork.Import(png),AutoFill=true,Angle=31};
            using(var image=art.GetImage())using(var mono=art.Mono(image)){
                art.Pan(image,new RectangleF(0,0,1600,2400),0,0,10000,-10000);
                Check(Math.Abs(art.PanX)<=1 && Math.Abs(art.PanY)<=1,"rotated fill pan bounds");
                using(var result=art.Make(mono).Image())Check(result.Size==inch.Pixels,"image to label");
            }
            using(var original=art.GetImage())using(var mono=art.Mono(original)){
                var actual=art.Make(mono,custom);
                using(var page=custom.Render(actual)){
                    Check(page.Size==custom.Pixels && actual.FullBleed && art.Layout(custom,new RectangleF(0,0,300,200)).Width==300,"LOGO fills entire paper");
                }
                Output.Save(Path.Combine(dir,"logo-wide.pdf"),new List<Slip>{actual},custom);
                using(var dialog=new StockEditor(custom,null,art,mono))Capture(dialog,Path.Combine(dir,"logo-paper.png"));
            }
            var xml=Identity.Settings("artwork.xml");art.Save(xml);
            Check(Artwork.Load(xml).AutoFill && Artwork.Load(xml).Angle==31,"artwork persists separately");
            using(var window=new LabelsForm(new string[0])){
                Check(Application.ProductName=="JCW-Label" && Application.CompanyName=="JC.WAAKU","Windows product identity");
                Check(window.Font.FontFamily.GetName(1033)=="WAAKU Fold SemiBold" || window.Font.FontFamily.GetName(1033)=="WAAKU Fold","embedded WAAKU Fold");
                Check(window.Text=="JCW-Label｜JC.WAAKU" && window.Icon!=null,"window branding");
                var bar=window.Controls["teaBar"];var link=(Button)bar.Controls["teaLink"];
                Check((string)link.Tag=="https://link.jc-factory.net/" && link.Text=="" && link.AccessibleName=="JC.WAAKU","footer URL and credit");
                var labels=Get<List<Slip>>(window,"labels");labels.AddRange(slips);
                var list=Get<CheckedListBox>(window,"list");
                foreach(var slip in slips)list.Items.Add(slip,slip.No<=3);
                list.SelectedIndex=0;
                Check(Get<PictureBox>(window,"preview").Image!=null && !Get<Button>(window,"print").Enabled,"preview, print disabled without printer");
                Capture(window,Path.Combine(dir,"preview.png"));
                var pic=link.Image;
                var open=Get<Button>(window,"choose");
                Check(open.BackColor==Color.FromArgb(77,222,199) && window.BackColor==Color.FromArgb(10,16,20),"native colour scheme on launch");
                var oldTint=((Bitmap)Get<PictureBox>(window,"preview").Image).GetPixel(0,0);
                ((RadioButton)bar.Controls["teaLight"]).Checked=true;
                Check(Tea.Light && link.Image!=pic && !((RadioButton)bar.Controls["teaDark"]).Checked && list.CheckedItems.Count==3,"light mode, logo swap and preserved selection");
                Capture(window,Path.Combine(dir,"light.png"));
                ((RadioButton)bar.Controls["teaDark"]).Checked=true;
                Check(!Tea.Light && File.ReadAllText(Identity.Settings("appearance.txt"))=="dark","dark selection persists");
                Check(open.BackColor==Color.FromArgb(77,222,199) && window.BackColor==Color.FromArgb(10,16,20) &&
                    oldTint==((Bitmap)Get<PictureBox>(window,"preview").Image).GetPixel(0,0),"original accent, background and preview restored");
                window.SetStock(custom);
                Check(list.CheckedItems.Count==3 && list.SelectedIndex==0 && Get<PictureBox>(window,"preview").Image.Size==custom.Pixels,"changing paper preserves selection and preview");
                var logoButton=Get<Button>(window,"logoButton");
                Check(window.CloseButton.Left>logoButton.Right && window.CloseButton.Top==logoButton.Top && window.CloseButton.Left-logoButton.Right<24,"close next to LOGO print");
                Check(window.IsGrip(logoButton.Parent,new Point(620,23)) && !window.IsGrip(logoButton,new Point(755,24)) && !window.IsGrip(window.CloseButton,new Point(868,25)),"drag hit areas exclude buttons");
                Check(window.EdgeAt(new Point(1,1))==5 && window.EdgeAt(new Point(window.Width-1,window.Height-1))==10 && window.EdgeAt(new Point(100,80))==0,"corner and interior hit test");
                var sized=WindowFrame.Stretch(window.Bounds,new Point(999,999),5,window.MinimumSize);
                Check(sized.Right==window.Right && sized.Bottom==window.Bottom && sized.Size==window.MinimumSize,"resize respects minimum and opposite corner");
                var normal=window.Bounds;
                window.ToggleSize();Application.DoEvents();
                Check(window.WindowState==FormWindowState.Maximized,"maximize from header");
                window.ToggleSize();Application.DoEvents();
                Check(window.WindowState==FormWindowState.Normal && window.Size==normal.Size,"restore from header");
                window.Size=window.MinimumSize;
                var paperButton=Get<Button>(window,"sizeButton");
                Check(!paperButton.Bounds.IntersectsWith(Get<Button>(window,"logoButton").Bounds) && !paperButton.Bounds.IntersectsWith(Get<Button>(window,"layoutButton").Bounds),"no overlapping toolbar buttons at minimum width");
                Check(!Get<Label>(window,"status").Bounds.IntersectsWith(bar.Bounds),"footer at minimum width");
                Check(window.CloseButton.Left>logoButton.Right && logoButton.Left>paperButton.Right,"minimum width toolbar spacing");
                window.SetStock(Stock.Inches(19.685m,18.999m));
                Capture(window,Path.Combine(dir,"long.png"));
                window.SetStock(inch);
                Capture(window,Path.Combine(dir,"compact.png"));
                window.CloseButton.PerformClick();
                Check(window.IsDisposed,"X closes main window");
            }
            using(var editor=new LayoutEditor(grid,null)){
                var bitmap=Task.Run(()=>Reader.LogoPage(input,1,false,out count)).GetAwaiter().GetResult();
                typeof(LayoutEditor).GetField("page",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(editor,bitmap);
                Capture(editor,Path.Combine(dir,"grid.png"));
                editor.CloseButton.PerformClick();Check(editor.IsDisposed,"X closes grid editor");
            }
            if(System.Drawing.Printing.PrinterSettings.InstalledPrinters.Cast<string>().Contains(LogoSpeed.Printer)){
                using(var job=Output.Prepare(LogoSpeed.Printer,subset)){
                    var paper=job.DefaultPageSettings.PaperSize;
                    Check(inch.Matches(new Size(paper.Width,paper.Height)),"D520 paper probe only");
                }
                try{
                    using(var job=Output.Prepare(LogoSpeed.Printer,subset,custom))
                        Check(custom.Matches(job.DefaultPageSettings.Bounds.Size),"D520 accepted 60 x 40 mm, no print");
                }catch(Exception e){
                    if(!e.Message.Contains(Ui.NoDriver))throw;
                    Check(true,"D520 rejected 60 x 40 mm, stopped before printing");
                }
                var rotated=Stock.Inches(6,4);
                try{
                    using(var job=Output.Prepare(LogoSpeed.Printer,subset,rotated))
                        Check(rotated.Matches(job.DefaultPageSettings.Bounds.Size),"D520 landscape rotated stock, no print");
                }catch(Exception e){
                    if(!e.Message.Contains(Ui.NoDriver))throw;
                    Check(true,"D520 rejected rotated stock, stopped before printing");
                }
            }else Console.WriteLine("SKIP D520 driver not installed");
            Stock.Inches(3,2).Save();
            using(var logo=new LogoForm("",xml)){
                Check(logo.model.AutoFill && logo.Controls["teaBar"].Controls["teaLink"]!=null,"LOGO view and footer");
                Check(logo.Paper.Title==Stock.Inches(3,2).Title && Math.Abs(logo.canvas.Area().Width/logo.canvas.Area().Height-1.5)<.01,"shared LOGO stock and canvas ratio");
                Check(logo.Text==Ui.LogoTitle && logo.Icon!=null,"artwork branding");
                Capture(logo,Path.Combine(dir,"art.png"));
                ((RadioButton)logo.Controls["teaBar"].Controls["teaLight"]).Checked=true;
                Capture(logo,Path.Combine(dir,"art-light.png"));
                var tip=(Label)logo.Controls.Find("logoPaperTip",true).Single();
                Check(tip.Visible && (tip.Text.Contains("3～5 mm")||tip.Text.Contains("3–5 mm")) && tip.Parent.Controls.Cast<Control>().All(c=>c==tip||!c.Visible||!c.Bounds.IntersectsWith(tip.Bounds)),"LOGO paper hint clear of controls");
                Check(TextRenderer.MeasureText(tip.Text,tip.Font).Width<=tip.ClientSize.Width,"LOGO paper hint fits");
                var notice=(Label)logo.Controls.Find("driverNotice",true).Single();
                var measure=TextRenderer.MeasureText(notice.Text,notice.Font,new Size(notice.Width,1000),TextFormatFlags.WordBreak);
                Check(measure.Height<=notice.Height,"D520 warning fits");
                var density=Get<ComboBox>(logo,"density");
                Check(density.Items[1].ToString()=="0"+Ui.Lightest && density.Items[16].ToString()=="15"+Ui.Darkest,"localized density range");
                var bleed=Get<NumericUpDown>(logo,"bleed");
                Check(bleed.Visible && bleed.Value==1m && !Get<NumericUpDown>(logo,"zoom").Visible,"automatic bleed replaces zoom");
                bleed.Value=1.4m;logo.fill.Checked=false;
                Check(!bleed.Visible && Get<NumericUpDown>(logo,"zoom").Visible,"manual zoom restored");
                logo.fill.Checked=true;
                Check(logo.Persist() && Artwork.Load(xml).Edge==1.4m,"custom bleed round trip");
                logo.BeginCrop();logo.CloseButton.PerformClick();
                Check(!logo.IsDisposed && !logo.canvas.Trim,"close cancels active crop first");
                logo.CloseButton.PerformClick();Check(logo.IsDisposed,"X leaves LOGO editor");
            }
            Console.WriteLine("PASS "+passed+" checks, no jobs sent. "+dir);return 0;
    }
}
