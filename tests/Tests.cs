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
    [STAThread] static int Main(){
        try{
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-"+Guid.NewGuid().ToString("N").Substring(0,8));
            Directory.CreateDirectory(dir);Identity.TestHome=dir;
            var input=Path.Combine(dir,"sample.pdf");
            var output=Path.Combine(dir,"result.pdf");
            Output.Save(input,new List<Slip>{Sample(1),Sample(5)});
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
            var subset=new List<Slip>{slips[1],slips[6]};
            Output.Save(output,subset);
            string pdf=Encoding.ASCII.GetString(File.ReadAllBytes(output));
            Check(pdf.Contains("/Count 2 ") && pdf.Contains("283.464567 425.19685"),"selection and 100 x 150 mm MediaBox");
            var custom=new Stock{Width=60,Height=40,Margin=2};
            var inch=new Stock{Width=101.6m,Height=152.4m};
            Check(inch.PrintSize==new Size(400,600) && Stock.Points(inch.Width)=="288" && Stock.Points(inch.Height)=="432","4 x 6 in is distinct from metric");
            Check(custom.Title=="60 × 40 mm" && custom.FilePart=="60x40mm" && custom.Pixels==new Size(960,640),"custom paper size and name");
            Check(new Stock{Width=500,Height=500}.Pixels.Width==4096,"bounded large raster");
            Fails<InvalidDataException>(()=>new Stock{Width=0}.Validate(),"reject zero width");
            Fails<InvalidDataException>(()=>new Stock{Width=30,Margin=15}.Validate(),"reject margins covering label");
            Fails<InvalidDataException>(()=>new Stock{Height=33.12m}.Validate(),"reject hidden precision");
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
            inch.Save();custom.Save();custom.Save();
            Check(Stock.Load().Margin==2 && Stock.History().Count==2 && Stock.History()[1].Width==101.6m,"recent paper, decimal persistence and deduplication");
            File.WriteAllText(Identity.Settings("paper.xml"),"<bad/>");
            Check(Stock.Load().Title=="100 × 150 mm","invalid profile falls back to default");
            new Stock().Save();
            using(var editor=new StockEditor(custom,slips[0],null,null)){
                Capture(editor,Path.Combine(dir,"paper.png"));
                var swap=editor.Controls.OfType<Button>().Single(b=>b.AccessibleName=="交換寬高");
                editor.Controls.OfType<Button>().Single(b=>b.Text=="50 × 30").PerformClick();
                Check(editor.Result.Margin==2,"preset preserves chosen margin");
                editor.Controls.OfType<Button>().Single(b=>b.Text=="60 × 40").PerformClick();
                swap.PerformClick();Check(editor.Result.Width==40 && editor.Result.Height==60,"swap paper width and height");
                Get<NumericUpDown>(editor,"pad").Value=22;
                Check(!Get<Button>(editor,"apply").Enabled,"invalid margin disables apply");
                editor.Controls.OfType<Button>().Single(b=>b.Text=="恢復預設").PerformClick();
                Check(editor.Result.Width==100 && editor.Result.Height==150 && editor.Result.Margin==0 && Get<Button>(editor,"apply").Enabled,"one click reset");
                editor.Controls.OfType<Button>().Single(b=>b.Text=="50 × 30").PerformClick();
                Check(editor.Result.Width==50 && editor.Result.Height==30,"one click preset");
            }
            Check(Stock.Load().Width==100,"cancel leaves saved paper unchanged");
            using(var picked=Task.Run(()=>Reader.LogoPage(output,2,true,out count)).GetAwaiter().GetResult()){
                Check(count==2 && picked.Height>=4094,"independent LOGO PDF page 2");
            }
            Fails<InvalidDataException>(()=>Task.Run(()=>Reader.LogoPage(output,3,true,out count)).GetAwaiter().GetResult(),"invalid PDF page");
            var manual=Task.Run(()=>Reader.Read(new[]{input},grid)).GetAwaiter().GetResult();
            Check(manual.Count==8 && manual[3].Cell==4 && manual[4].Cell==1,"grid order across pages");
            var single=new Layout{Auto=false,Columns=1,Rows=1};
            Check(Task.Run(()=>Reader.Read(new[]{input},single)).GetAwaiter().GetResult().Count==2,"single page mode");
            string png=Path.Combine(dir,"sample.png");
            using(var sample=Identity.Sample())sample.Save(png,ImageFormat.Png);
            var art=new Artwork{Picture=Artwork.Import(png),AutoFill=true,Angle=31};
            using(var image=art.GetImage())using(var mono=art.Mono(image)){
                art.Pan(image,new RectangleF(0,0,1600,2400),0,0,10000,-10000);
                Check(Math.Abs(art.PanX)<=1 && Math.Abs(art.PanY)<=1,"rotated fill pan bounds");
                using(var result=art.Make(mono).Image())Check(result.Width==1600 && result.Height==2400,"image to label");
            }
            using(var original=art.GetImage())using(var mono=art.Mono(original)){
                var actual=art.Make(mono,custom);
                using(var page=custom.Render(actual)){
                    Check(page.Size==custom.Pixels && page.GetPixel(20,50).G==255,"LOGO respects paper and margin");
                }
                Output.Save(Path.Combine(dir,"logo-wide.pdf"),new List<Slip>{actual},custom);
                using(var dialog=new StockEditor(custom,null,art,mono))Capture(dialog,Path.Combine(dir,"logo-paper.png"));
            }
            var xml=Identity.Settings("artwork.xml");art.Save(xml);
            Check(Artwork.Load(xml).AutoFill && Artwork.Load(xml).Angle==31,"artwork persists separately");
            using(var window=new LabelsForm(new string[0])){
                Check(window.Text=="Label Slicer｜JC.WORK" && window.Icon!=null,"window branding");
                var link=window.Controls.OfType<LinkLabel>().Single();
                Check((string)link.Tag=="https://link.jc-factory.net/" && link.Text.StartsWith("jc.work"),"footer URL and credit");
                var labels=Get<List<Slip>>(window,"labels");labels.AddRange(slips);
                var list=Get<CheckedListBox>(window,"list");
                foreach(var slip in slips)list.Items.Add(slip,slip.No<=3);
                list.SelectedIndex=0;
                Check(Get<PictureBox>(window,"preview").Image!=null && !Get<Button>(window,"print").Enabled,"preview, print disabled without printer");
                Capture(window,Path.Combine(dir,"preview.png"));
                window.SetStock(custom);
                Check(list.CheckedItems.Count==3 && list.SelectedIndex==0 && Get<PictureBox>(window,"preview").Image.Size==custom.Pixels,"changing paper preserves selection and preview");
                window.Size=window.MinimumSize;
                var paperButton=Get<Button>(window,"sizeButton");
                Check(!paperButton.Bounds.IntersectsWith(Get<Button>(window,"logoButton").Bounds) && !paperButton.Bounds.IntersectsWith(Get<Button>(window,"layoutButton").Bounds),"no overlapping toolbar buttons at minimum width");
                Check(!Get<Label>(window,"status").Bounds.IntersectsWith(link.Bounds),"footer at minimum width");
            }
            using(var editor=new LayoutEditor(grid,null)){
                var bitmap=Task.Run(()=>Reader.LogoPage(input,1,false,out count)).GetAwaiter().GetResult();
                typeof(LayoutEditor).GetField("page",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(editor,bitmap);
                Capture(editor,Path.Combine(dir,"grid.png"));
            }
            if(System.Drawing.Printing.PrinterSettings.InstalledPrinters.Cast<string>().Contains(LogoSpeed.Printer)){
                using(var job=Output.Prepare(LogoSpeed.Printer,subset)){
                    var paper=job.DefaultPageSettings.PaperSize;
                    Check(Math.Abs(paper.Width-394)<=1 && Math.Abs(paper.Height-591)<=1,"D520 paper probe only");
                }
                try{
                    using(var job=Output.Prepare(LogoSpeed.Printer,subset,custom))
                        Check(custom.Matches(job.DefaultPageSettings.Bounds.Size),"D520 accepted 60 x 40 mm, no print");
                }catch(Exception e){
                    if(!e.Message.Contains("驅動未提供"))throw;
                    Check(true,"D520 rejected 60 x 40 mm, stopped before printing");
                }
                var rotated=new Stock{Width=150,Height=100};
                try{
                    using(var job=Output.Prepare(LogoSpeed.Printer,subset,rotated))
                        Check(rotated.Matches(job.DefaultPageSettings.Bounds.Size),"D520 landscape rotated stock, no print");
                }catch(Exception e){
                    if(!e.Message.Contains("驅動未提供"))throw;
                    Check(true,"D520 rejected rotated stock, stopped before printing");
                }
            }else Console.WriteLine("SKIP D520 driver not installed");
            custom.Save();
            using(var logo=new LogoForm("",xml)){
                Check(logo.model.AutoFill && logo.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<LinkLabel>()).Any(),"LOGO view and footer");
                Check(logo.Paper.Title==custom.Title && Math.Abs(logo.canvas.Area().Width/logo.canvas.Area().Height-1.5)<.01,"shared LOGO stock and canvas ratio");
                Check(logo.Text=="LOGO 列印｜JC.WORK" && logo.Icon!=null,"artwork branding");
                Capture(logo,Path.Combine(dir,"art.png"));
            }
            Console.WriteLine("PASS "+passed+" checks, no jobs sent. "+dir);return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
