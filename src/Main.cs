using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.IO.Compression;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

class Slip {
 public string FileName; public int Page,No,Cell; public bool FixedDirection,Finished,FullBleed; public Size EdgePixels; public byte[] Png,FamilyDots;
 public override string ToString(){return string.Format(Ui.LabelNumber,No,Page)+(Cell==0?"":Ui.Cell+Cell);}
 public Bitmap Image(){return Open(Png);}
 public static Bitmap Open(byte[] png){using(var m=new MemoryStream(png))using(var b=new Bitmap(m))return new Bitmap(b);}
}
class Reader {
 static void Await(Windows.Foundation.IAsyncInfo op){int n=0;while(op.Status==Windows.Foundation.AsyncStatus.Started){if(++n>6000){op.Cancel();throw new TimeoutException(Ui.Timeout);} System.Threading.Thread.Sleep(10);}if(op.Status==Windows.Foundation.AsyncStatus.Error)throw op.ErrorCode; if(op.Status==Windows.Foundation.AsyncStatus.Canceled)throw new OperationCanceledException();}
 static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op){Await(op);return op.GetResults();}
 static void Wait(Windows.Foundation.IAsyncAction op){Await(op);op.GetResults();}
 static Bitmap Render(PdfPage page,int width) {
  var opt=new PdfPageRenderOptions();opt.DestinationWidth=(uint)width;
  using(var stream=new InMemoryRandomAccessStream()){
   Wait(page.RenderToStreamAsync(stream,opt)); stream.Seek(0);
   using(var rd=new DataReader(stream)){
    var buf=new byte[stream.Size]; Wait<uint>(rd.LoadAsync((uint)buf.Length));rd.ReadBytes(buf);
    using(var mem=new MemoryStream(buf))using(var src=new Bitmap(mem)){
     var b=new Bitmap(src.Width,src.Height,PixelFormat.Format32bppArgb);
     using(var g=Graphics.FromImage(b)){g.Clear(Color.White);
      // Render in pixel units even when the PDF bitmap carries a non-screen DPI.
      g.DrawImage(src,new Rectangle(0,0,b.Width,b.Height),0,0,src.Width,src.Height,GraphicsUnit.Pixel);}
     return b;
    }
   }
  }
 }
 // LOGO 模式讀整頁，與交貨便的虛線偵測分開。
 internal static Bitmap LogoPage(string path,int number,bool final,out int count) {
  var file=Wait(StorageFile.GetFileFromPathAsync(Path.GetFullPath(path)));
  using(var stream=Wait(file.OpenAsync(FileAccessMode.Read))){
   var doc=Wait(PdfDocument.LoadFromStreamAsync(stream));
   count=checked((int)doc.PageCount);
   if(number<1||number>count)throw new InvalidDataException(Ui.MissingPage);
   using(var page=doc.GetPage((uint)(number-1))){
    double w=page.Size.Width,h=page.Size.Height;
    if(!(w>0&&h>0)||double.IsInfinity(w+h))throw new InvalidDataException(Ui.InvalidPage);
    int edge=final||count==1?4096:850;
    int width=(int)Math.Floor(edge*w/Math.Max(w,h));
    if(width<1||width*h/w<1)throw new InvalidDataException(Ui.BadRatio);
    return Render(page,width);
   }
  }
 }

 public static byte[] Grey(Bitmap b){
  var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  try{
   var a=new byte[b.Width*b.Height]; var row=new byte[b.Width*4];
   for(int y=0;y<b.Height;y++){
    Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);
    for(int x=0;x<b.Width;x++)a[y*b.Width+x]=row[4*x+1];
   }return a;
  }finally{b.UnlockBits(data);}
 }
 int w,h;byte[] pix;
 bool Dark(int x,int y){return x>=0&&x<w&&y>=0&&y<h&&pix[y*w+x]<172;}
 class Bar {public int x,r,y;public int Width {get{return r-x+1;}}}
 List<Bar> Horizontal(){
  var lines=new List<Bar>(); int min=Math.Max(90,(int)(w*.18));
  for(int y=0;y<h;y++){
   int start=-1,last=-1;
   for(int x=0;x<=w+1;x++){
    if(Dark(x,y)){if(start<0)start=x;last=x;continue;}
    if(start<0||x-last<2)continue;
    if(last-start+1>=min)lines.Add(new Bar{x=start,r=last,y=y});
    start=-1;
   }
  }return lines;
 }
 bool VLine(int x,int top,int bottom){
  int hit=0;for(int y=top;y<=bottom;y++)for(int d=-3;d<=3;d++)if(Dark(x+d,y)){hit++;break;}
  return hit>=(bottom-top+1)*.96;
 }
 bool HasCode(Rectangle a,bool right=false){
  int hits=0;
  for(int y=a.Top+a.Height/10;y<a.Top+a.Height*38/100;y+=3){
   int n=0;bool prev=false;
   for(int x=a.Left+(right?a.Width*66/100:a.Width/4);x<a.Left+(right?a.Width*99/100:a.Width*3/4);x++){
    bool ink=Dark(x,y);if(ink!=prev)n++;prev=ink;
   }if(n>=12)hits++;
  }return hits>=Math.Max(3,a.Height/40);
 }
 // Find repeated dash/gap patterns parallel to each solid edge. Missing outer
 // cuts are mirrored from the facing separator rather than treating A4 as four labels.
 int Dash(Rectangle box,bool vertical,int direction){
  int begin=vertical?box.Top:box.Left, len=vertical?box.Height:box.Width;
  int edge=vertical?(direction<0?box.Left:box.Right-1):(direction<0?box.Top:box.Bottom-1);
  for(int off=Math.Max(3,box.Width/70);off<=box.Width/14;off++){
   int fixedPos=edge+direction*off, count=0,trans=0,maxRun=0,run=0;bool prev=false;
   for(int i=begin;i<begin+len;i++){
    bool ink=vertical?Dark(fixedPos,i):Dark(i,fixedPos);
    if(ink)count++;
    if(ink!=prev){trans++;prev=ink;run=0;}run++;maxRun=Math.Max(run,maxRun);
   }
   if(count>.28*len&&count<.83*len&&trans>=16&&maxRun<len/10)return off;
  }return 0;
 }
 public List<Rectangle> Scan(Bitmap im){
  w=im.Width;h=im.Height;pix=Grey(im);
  var bars=Horizontal();var found=new List<Rectangle>();
  foreach(var top in bars){
   if(found.Any(b=>Math.Abs(b.Top-top.y)<10 && Math.Abs(b.Left-top.x)<10))continue;
   foreach(var bottom in bars){
    int dy=bottom.y-top.y;
    if(dy<1.32*top.Width)continue;if(dy>1.78*top.Width)break;
    if(Math.Abs(bottom.x-top.x)>5||Math.Abs(bottom.r-top.r)>5)continue;
    if(!VLine(top.x,top.y,bottom.y)||!VLine(top.r,top.y,bottom.y))continue;
    var box=Rectangle.FromLTRB(Math.Min(top.x,bottom.x),top.y,Math.Max(top.r,bottom.r)+1,bottom.y+1);
    while(Dark(box.Left+box.Width/2,box.Bottom)&&box.Bottom<h)box.Height++;
    if(!((dy<=1.66*top.Width && HasCode(box)) ||
         (dy>=1.40*top.Width && HasCode(box,true))))continue;
    if(!found.Any(b=>b.IntersectsWith(box)))found.Add(box);
    break;
   }
  }
  if(found.Count==0){
   int ink=0; for(int y=h/20;y<h-h/20;y++)for(int x=0;x<w;x++)if(Dark(x,y))ink++;
   if(ink>w*h*.001)throw new InvalidDataException(Ui.NoBorder);
  }
  // A partially clipped last label should never silently disappear.
  foreach(var t in bars){
   if(t.Width<w*.25||found.Any(b=>b.Contains(t.x+t.Width/2,t.y)))continue;
   var test=new Rectangle(t.x,t.y,t.Width,(int)(t.Width*1.48));
   if((HasCode(test)||HasCode(test,true))&&VLine(t.x,t.y,Math.Min(h-1,t.y+t.Width/2)))throw new InvalidDataException(Ui.Truncated);
  }
  return found.OrderBy(r=>r.Top/Math.Max(1,found.Count>0?found[0].Height/2:1)).ThenBy(r=>r.Left).ToList();
 }
 public static void Fit(Graphics g,Image im,RectangleF dest){
  g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
  g.DrawImage(im,dest,new RectangleF(0,0,im.Width,im.Height),GraphicsUnit.Pixel);
 }
 byte[] Crop(Bitmap page,Rectangle b,out byte[] dots){
  int dx=Math.Max(Dash(b,true,-1),Dash(b,true,1)),dy=Math.Max(Dash(b,false,-1),Dash(b,false,1));
  // Use the space inside the dashed cuts. Leave the QR square and center any extra white space.
  double padX=dx>0?dx:b.Width*.037, padY=dy>0?dy:b.Width*.037;
  var r=Rectangle.Inflate(b,Math.Max(1,b.Width/200),Math.Max(1,b.Width/200));
  r.Intersect(new Rectangle(0,0,w,h));
  double scale=Math.Min(1600.0/(b.Width+2*padX),2400.0/(b.Height+2*padY));
  int rw=(int)Math.Round(r.Width*scale);
  int rh=(int)Math.Round(r.Height*scale);
  using(var dest=new Bitmap(1600,2400)){
   dest.SetResolution(406.4f,406.4f);
   using(var g=Graphics.FromImage(dest)){g.Clear(Color.White);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
     var area=new RectangleF((float)r.X*page.Width/w,(float)r.Y*page.Height/h,(float)r.Width*page.Width/w,(float)r.Height*page.Height/h);
     g.DrawImage(page,new RectangleF((1600-rw)/2,(2400-rh)/2,rw,rh),area,GraphicsUnit.Pixel);}
   dots=HasCode(b,true)?FamilyLabel.TryLayout(dest):null;
   using(var mem=new MemoryStream()){dest.Save(mem,ImageFormat.Png);return mem.ToArray();}
  }
 }
 public static List<Slip> Read(string[] names){return Read(names,new Layout());}
 public static List<Slip> Read(string[] names,Layout layout){
  layout.Validate();
  var result=new List<Slip>();
  foreach(var name in names.Distinct(StringComparer.OrdinalIgnoreCase)){
   var file=Wait(StorageFile.GetFileFromPathAsync(Path.GetFullPath(name)));
   var doc=Wait(PdfDocument.LoadFromFileAsync(file));
   for(uint n=0;n<doc.PageCount;n++){
    try{using(var page=doc.GetPage(n)){
     if(page.Size.Width<1||page.Size.Height<1||page.Size.Height/page.Size.Width>(layout.Auto?4:100)||page.Size.Width/page.Size.Height>(layout.Auto?8:100))throw new InvalidDataException(Ui.BadPage);
     if(!layout.Auto){
        using(var full=Render(page,Math.Min(4100,(int)(5800.0*page.Size.Width/page.Size.Height)))){
          int cell=0;
          foreach(var rect in layout.Boxes(full.Size)){
            cell++;
            result.Add(new Slip{FileName=Path.GetFileName(name),No=result.Count+1,Page=(int)n+1,Png=Layout.Frame(full,rect,layout.Turn),Cell=cell,FixedDirection=layout.Turn});
          }
        }
        continue;
      }
      var reader=new Reader();
     using(var im=Render(page,1680)){
      var boxes=reader.Scan(im);if(boxes.Count==0)continue;
      using(var full=Render(page,Math.Min(Math.Min(4100,(int)(5800.0*page.Size.Width/page.Size.Height)),(int)(1680*1500.0/boxes.Min(b=>b.Width)))))foreach(var b in boxes){
       byte[] dots;
       var original=reader.Crop(full,b,out dots);
       result.Add(new Slip{FileName=Path.GetFileName(name),No=result.Count+1,Page=(int)n+1,Png=original,FamilyDots=dots});
      }
     }
    }}catch(Exception e){throw new InvalidDataException(Path.GetFileName(name)+Ui.FilePage+(n+1)+Ui.FileReason+e.Message);}
   }
  }
  if(result.Count==0)throw new InvalidDataException(Ui.NoLabels);return result;
 }
}

class Output {
 internal static RectangleF PrintTarget(Slip slip,Size image,Size page,RectangleF printable){
  if(!slip.Finished || !slip.FullBleed)
   return Stock.Fit(image,new RectangleF(0,0,printable.Width,printable.Height));
  // OriginAtMargins=false places (0,0) at the printable origin. Preserve the
  // physical trim box even when the driver rounds the two paper axes differently.
  int w=image.Width-2*slip.EdgePixels.Width,h=image.Height-2*slip.EdgePixels.Height;
  float width=Math.Max(page.Width,printable.Right),height=Math.Max(page.Height,printable.Bottom);
  float scale=Math.Max(width/w,height/h);
  float dw=image.Width*scale,dh=image.Height*scale;
  return new RectangleF((width-dw)*.5f-printable.X,(height-dh)*.5f-printable.Y,dw,dh);
 }
 internal static void DrawPage(Graphics g,Slip slip,Stock stock,Size page,RectangleF printable){
  if(stock.UseDots(slip) && page==new Size(400,600) &&
     Math.Abs(g.DpiX-203)<.25f && Math.Abs(g.DpiY-203)<.25f &&
     Math.Abs(printable.X)<.1f && Math.Abs(printable.Y)<.1f &&
     Math.Abs(printable.Width-400)<.1f && Math.Abs(printable.Height-600)<.1f){
   var state=g.Save();
   try{
    using(var image=stock.Render(slip)){
     g.PageUnit=GraphicsUnit.Pixel;
     g.InterpolationMode=InterpolationMode.NearestNeighbor;
     g.PixelOffsetMode=PixelOffsetMode.Half;
     g.DrawImage(image,new Rectangle(Point.Empty,image.Size),0,0,image.Width,image.Height,GraphicsUnit.Pixel);
    }
   }finally{g.Restore(state);}
   return;
  }
  bool full=slip.Finished && slip.FullBleed;
  using(var im=full?slip.Image():stock.Render(slip)){
   var target=PrintTarget(slip,im.Size,page,printable);
   if(full)Artwork.PaintEdge(g,im,target);else Reader.Fit(g,im,target);
  }
 }
 public static PrintDocument Prepare(string name,List<Slip> pages){return Prepare(name,pages,new Stock());}
 public static PrintDocument Prepare(string name,List<Slip> pages,Stock stock){
  stock.Validate();
  if(pages.Count==0)throw new InvalidOperationException(Ui.CheckFirst);
  var job=new PrintDocument();
  try{
  job.DocumentName="JC.WAAKU "+stock.Title+" • "+Ui.Sheets(pages.Count);
  job.PrinterSettings.PrinterName=name;
  if(!job.PrinterSettings.IsValid)throw new Exception(Ui.SelectInstalled);
  job.PrinterSettings.Copies=1; job.OriginAtMargins=false;
  bool landscape;
  var paper=stock.Select(job.PrinterSettings.PaperSizes.Cast<PaperSize>(),out landscape);
  var settings=job.DefaultPageSettings;
  settings.PaperSize=paper;settings.Landscape=landscape;settings.Margins=new Margins(0,0,0,0);
  if(job.PrinterSettings.CanDuplex)job.PrinterSettings.Duplex=Duplex.Simplex;
  VerifyDriver(job,stock);
  int i=0;
  job.PrintPage+=(sender,e)=>{
   if(!stock.Matches(e.PageBounds.Size)){e.Cancel=true;throw new Exception(Ui.PaperChanged);}
   var g=e.Graphics;g.PageUnit=GraphicsUnit.Display;
   var a=e.PageSettings.PrintableArea;
   DrawPage(g,pages[i],stock,e.PageBounds.Size,a);
   i++;e.HasMorePages=i<pages.Count;
  };
  return job;
  }catch{job.Dispose();throw;}
 }
 [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr h);
 internal static void VerifyDriver(PrintDocument job,Stock stock){
  var handle=job.PrinterSettings.GetHdevmode(job.DefaultPageSettings);
  try{
   var accepted=new PageSettings(job.PrinterSettings);
   accepted.SetHdevmode(handle);
   var a=accepted.PrintableArea;
   var size=stock.PrintSize;
   if(!stock.Matches(accepted.Bounds.Size) || a.Width<=0 || a.Height<=0 ||
      a.Right>size.Width+2 || a.Bottom>size.Height+2 ||
      a.Width<size.Width*.55f || a.Height<size.Height*.55f)
    throw new Exception(Ui.NoDriver+stock.Title+Ui.DriverHint);
  }finally{GlobalFree(handle);}
 }
 static void Text(Stream s,string t){byte[] b=Encoding.ASCII.GetBytes(t);s.Write(b,0,b.Length);}
 static byte[] Compressed(Slip slip,Stock stock){
  using(var img=stock.Render(slip))using(var ms=new MemoryStream()){
   byte[] v=Reader.Grey(img);
   // 8-bit grayscale, Flate with a zlib wrapper. No lossy JPEG recompression.
   uint a=1,b=0;
   for(int i=0;i<v.Length;i++){a=(a+v[i])%65521;b=(b+a)%65521;}
   ms.WriteByte(120);ms.WriteByte(156);
   using(var z=new DeflateStream(ms,CompressionMode.Compress,true)){z.Write(v,0,v.Length);}
   foreach(var n in new[]{b>>8,b&255,a>>8,a&255})ms.WriteByte((byte)n);
   return ms.ToArray();
  }
 }
 public static void Save(string path,List<Slip> slips){Save(path,slips,new Stock());}
 public static void Save(string path,List<Slip> slips,Stock stock){
  stock.Validate();
  string w=Stock.Points(stock.Width),h=Stock.Points(stock.Height);
  if(slips.Count==0)throw new InvalidOperationException(Ui.NothingSelected);
  if(File.Exists(path))throw new IOException(Ui.FileExists);
  var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var s=File.Open(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    var offsets=new List<long>();Action start=()=>{offsets.Add(s.Position);Text(s,offsets.Count+" 0 obj\n");};
    Text(s,"%PDF-1.4\n");start();Text(s,"<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
    start();Text(s,"<< /Type /Pages /Count "+slips.Count+" /Kids [");
    for(int i=0;i<slips.Count;i++)Text(s,(3+3*i)+" 0 R ");
    Text(s,"] >>\nendobj\n");
    for(int i=0;i<slips.Count;i++){
     start();Text(s,"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 "+w+" "+h+"] /Resources << /XObject << /Label "+(5+i*3)+" 0 R >> >> /Contents "+(4+i*3)+" 0 R >>\nendobj\n");
     string op="q "+w+" 0 0 "+h+" 0 0 cm /Label Do Q\n";
     start();Text(s,"<< /Length "+op.Length+" >>\nstream\n"+op+"endstream\nendobj\n");
     var px=stock.UseDots(slips[i])?FamilyLabel.Canvas:stock.Pixels;
     byte[] data=Compressed(slips[i],stock);
     start();Text(s,"<< /Type /XObject /Subtype /Image /Width "+px.Width+" /Height "+px.Height+" /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /Length "+data.Length+" >>\nstream\n");
     s.Write(data,0,data.Length);Text(s,"\nendstream\nendobj\n");
    }
    long end=s.Position;Text(s,"xref\n0 "+(offsets.Count+1)+"\n0000000000 65535 f \n");
    foreach(long n in offsets)Text(s,n.ToString("D10")+" 00000 n \n");
    Text(s,"trailer\n<< /Size "+(offsets.Count+1)+" /Root 1 0 R >>\nstartxref\n"+end+"\n%%EOF\n");
   }File.Move(tmp,path);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
}

class LabelsForm:WindowFrame {
 readonly Color dark=Color.FromArgb(218,231,232), teal=Color.FromArgb(77,222,199), paper=Color.FromArgb(23,33,38), bg=Color.FromArgb(10,16,20);
 readonly CheckBox original=new CheckBox{Text=Ui.Original,Checked=false,Cursor=Cursors.Hand};
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr wnd,int attr,ref int val,int size);
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);int enabled=1;
  if(DwmSetWindowAttribute(Handle,20,ref enabled,4)!=0)DwmSetWindowAttribute(Handle,19,ref enabled,4);
 }
 internal void RepaintTheme(){if(list.SelectedIndex>=0)ShowLabel();}
 Bitmap ForDisplay(Slip slip,bool white){
  if(white)return stock.Render(slip);
  using(var input=stock.Render(slip))using(var attr=new ImageAttributes()){
   // Only the on-screen bitmap is transformed. Never change the label used by Output.
   var result=new Bitmap(input.Width,input.Height);
   var tint=new ColorMatrix();
   if(Tea.Light){
    tint.Matrix00=-.81f;tint.Matrix11=-.81f;tint.Matrix22=-.76f;
    tint.Matrix40=1f;tint.Matrix41=.953f;tint.Matrix42=.863f;
   }else{
    tint.Matrix00=-.74f;tint.Matrix11=-.75f;tint.Matrix22=-.74f;
    tint.Matrix40=.86f;tint.Matrix41=.91f;tint.Matrix42=.92f;
   }
   attr.SetColorMatrix(tint);
   using(var g=Graphics.FromImage(result))g.DrawImage(input,new Rectangle(0,0,result.Width,result.Height),0,0,input.Width,input.Height,GraphicsUnit.Pixel,attr);
   return result;
  }
 }
 readonly Font normal=new Font(Ui.FontName,10f),bold=new Font(Ui.FontName,10f,FontStyle.Bold);
 readonly PictureBox preview=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent};
 readonly CheckedListBox list=new CheckedListBox{CheckOnClick=false,IntegralHeight=false,BorderStyle=BorderStyle.None,HorizontalScrollbar=true};
 readonly ComboBox printers=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
 readonly List<Slip> labels=new List<Slip>();
 readonly Label status=new Label(), info=new Label(), number=new Label(), source=new Label(),empty=new Label();
 Layout layout=global::Layout.Load();
 Stock stock=Stock.Load();
 readonly Button sizeButton=new Button();
 readonly Label orientation=new Label();
 string[] currentFiles;
 readonly Button layoutButton=new Button(),logoButton=new Button();
 readonly Button print=new Button(),save=new Button(),previous=new Button(),next=new Button(),choose=new Button(),all=new Button(),none=new Button(),refresh=new Button();
 bool busy,changing;string folder,stem;
 static string N(int n){return n.ToString("00");}
 void Put(Control p,Control c,int x,int y,int w,int h,AnchorStyles anchors){
  c.SetBounds(x,y,w,h);c.Anchor=anchors;p.Controls.Add(c);
 }
 Label Caption(Control p,Label l,string text,int x,int y,int w,int h,Font font,Color color,AnchorStyles anchors){
  l.Text=text;l.Font=font;l.ForeColor=color;l.TextAlign=ContentAlignment.MiddleLeft;l.AutoEllipsis=true;l.UseMnemonic=false;
  Put(p,l,x,y,w,h,anchors);return l;
 }
 void Btn(Control p,Button b,string text,int x,int y,int w,int h,Color color,Color fg,AnchorStyles anchors){
  b.Text=text;b.Font=bold;b.BackColor=color;b.ForeColor=fg;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;
  b.Paint+=(sender,e)=>{
   if(!b.Enabled){
    e.Graphics.Clear(Tea.Light?Tea.Card:Color.FromArgb(32,45,51));
    TextRenderer.DrawText(e.Graphics,b.Text,b.Font,b.ClientRectangle,Tea.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
   }
  };
  Put(p,b,x,y,w,h,anchors);
 }
 public LabelsForm(string[] args){
  var top=AnchorStyles.Top|AnchorStyles.Left;var bottom=AnchorStyles.Bottom|AnchorStyles.Left;var lr=AnchorStyles.Left|AnchorStyles.Right;
  AutoScaleMode=AutoScaleMode.None;Font=normal;ForeColor=dark;Text="JCW-Label｜JC.WAAKU";BackColor=bg;StartPosition=FormStartPosition.CenterScreen;
  var work=Screen.FromPoint(Cursor.Position).WorkingArea;
  ClientSize=new Size(902,730);MinimumSize=new Size(760,575);AllowDrop=true;
  var head=new Panel{BackColor=Color.FromArgb(14,30,34)}; Put(this,head,0,0,902,66,top|lr);
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  head.Paint+=(s,e)=>Identity.Paint(e.Graphics,18,14,38);
  Caption(head,new Label(),"JCW-Label",68,0,158,66,new Font(Ui.FontName,16,FontStyle.Bold),dark,top);
  Btn(head,sizeButton,stock.ButtonTitle,373,14,202,38,Color.FromArgb(23,62,64),teal,top);
  Stock.StyleButton(sizeButton);
  sizeButton.Click+=(s,e)=>{
   if(busy)return;
   using(var editor=new StockEditor(stock,list.SelectedItem as Slip,null,null)){
    if(editor.ShowDialog(this)==DialogResult.OK)SetStock(editor.Result);
   }
  };
  Btn(head,layoutButton,Ui.Template,225,14,138,38,bg,teal,top);
  layoutButton.Click+=(s,e)=>EditLayout();
  layoutButton.Text=layout.Title;

  Btn(head,logoButton,Ui.Logo,728,14,110,38,bg,teal,AnchorStyles.Top|AnchorStyles.Right);
  Toolbar(head,14,14,66,true);
  logoButton.Click+=(s,e)=>{
   if(busy)return;
   try{
    string file=Identity.Settings("artwork.xml");
    using(var win=new LogoForm(printers.Text,file)){win.ShowDialog(this);SetStock(win.Paper);}
   }catch(Exception err){MessageBox.Show(this,Ui.OpenError+err.Message,Ui.Logo);}
  };
  var left=new Panel{BackColor=paper};Put(this,left,0,66,335,624,top|bottom);
  Btn(left,choose,Ui.OpenPdf,18,16,299,42,teal,paper,top);
  Caption(left,source,Ui.DropHint,18,61,299,32,normal,dark,top);
  Caption(left,info,Ui.List,18,100,149,32,bold,dark,top);
  Btn(left,all,Ui.All,182,100,62,32,bg,teal,top);Btn(left,none,Ui.None,248,100,69,32,bg,teal,top);none.Font=new Font(normal.FontFamily,9);
  list.BackColor=Color.FromArgb(13,21,26);list.ForeColor=dark;list.Font=new Font(normal.FontFamily,11);
  Put(left,list,18,143,299,273,top|bottom);
  Caption(left,new Label(),Ui.Printer,18,425,140,32,bold,dark,bottom);
  Btn(left,refresh,Ui.Refresh,230,425,87,32,bg,teal,bottom);
  printers.DrawMode=DrawMode.OwnerDrawFixed;
  printers.DrawItem+=(o,ev)=>{
   bool selected=(ev.State & DrawItemState.Selected)!=0 && (ev.State & DrawItemState.ComboBoxEdit)==0;
   using(var b=new SolidBrush(Tea.Light?(selected?Tea.Box:Tea.Card):(selected?Color.FromArgb(19,75,74):bg)))ev.Graphics.FillRectangle(b,ev.Bounds);
   string text=ev.Index>=0?printers.Items[ev.Index].ToString():Ui.SelectPrinter;
   TextRenderer.DrawText(ev.Graphics,text,normal,ev.Bounds,Tea.Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
  };
  printers.BackColor=bg;printers.ForeColor=dark;printers.FlatStyle=FlatStyle.Flat;printers.Font=normal;printers.DropDownWidth=390;Put(left,printers,18,465,299,32,bottom);
  Caption(left,orientation,stock.Detail,18,494,191,30,normal,Color.FromArgb(168,190,191),bottom);
  original.ForeColor=dark;Put(left,original,212,494,112,30,bottom);
  original.CheckedChanged+=(s,e)=>ShowLabel();
  Btn(left,save,Ui.SavePdf,18,530,299,35,bg,teal,bottom);
  Btn(left,print,Ui.PrintSelected,18,573,299,39,teal,paper,bottom);
  var right=new Panel{BackColor=bg};Put(this,right,335,66,567,624,top|bottom|lr);
  Btn(right,previous,Ui.Previous,20,10,84,36,paper,teal,top);
  Btn(right,next,Ui.Next,463,10,84,36,paper,teal,AnchorStyles.Top|AnchorStyles.Right);
  Caption(right,number,Ui.PreviewLabel,107,9,353,38,bold,dark,top|lr).TextAlign=ContentAlignment.MiddleCenter;
  Put(right,preview,14,58,539,551,top|bottom|lr);
  Caption(right,empty,Ui.DropPdf,14,58,539,551,normal,dark,top|bottom|lr).TextAlign=ContentAlignment.MiddleCenter;
  empty.BringToFront();status.BackColor=Color.FromArgb(23,46,49);
  Caption(this,status,Ui.SafePrint,0,690,584,40,normal,dark,bottom|lr).Padding=new Padding(16,0,12,0);
  Tea.Add(this,584,690,318,40);
  if(work.Height<742||work.Width<914)Size=new Size(Math.Min(902,work.Width-12),Math.Min(730,work.Height-12));
  choose.Click+=(s,e)=>{using(var f=new OpenFileDialog{Title=Ui.SelectPdf,Filter=Ui.PdfFilter,Multiselect=true,InitialDirectory=folder??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")})if(f.ShowDialog(this)==DialogResult.OK)OpenFiles(f.FileNames);};
  DragEnter+=(s,e)=>{if(!busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  DragDrop+=(s,e)=>{if(!busy)OpenFiles((string[])e.Data.GetData(DataFormats.FileDrop));};
  list.SelectedIndexChanged+=(s,e)=>ShowLabel();
  list.ItemCheck+=(s,e)=>{if(!changing&&IsHandleCreated)BeginInvoke((Action)UpdateButtons);};
  all.Click+=(s,e)=>SelectAll(true);none.Click+=(s,e)=>SelectAll(false);
  next.Click+=(s,e)=>{if(list.SelectedIndex+1<labels.Count)list.SelectedIndex++;};
  previous.Click+=(s,e)=>{if(list.SelectedIndex>0)list.SelectedIndex--;};
  refresh.Click+=(s,e)=>FindPrinters();
  printers.SelectedIndexChanged+=(s,e)=>UpdateButtons();
  print.Click+=(s,e)=>Send();save.Click+=(s,e)=>Export();
  FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
  Shown+=(s,e)=>{FindPrinters();if(args.Length>0)OpenFiles(args);};
  UpdateButtons();
 }
 internal void SetStock(Stock value){
  stock=value;sizeButton.Text=stock.ButtonTitle;
  orientation.Text=stock.Detail;ShowLabel();
  status.Text=Ui.PaperStatus+stock.Title+Ui.CheckPaper;
 }
 void EditLayout(){
  if(busy)return;
  using(var dialog=new LayoutEditor(layout,currentFiles==null?null:currentFiles[0])){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   layout=dialog.Result;
   layoutButton.Text=layout.Title;
   status.Text=Ui.Applied+layout.Title+Ui.Stop;
   if(currentFiles!=null)OpenFiles(currentFiles);
  }
 }
 void FindPrinters(){
  var was=printers.SelectedItem as string;printers.Items.Clear();
  try{
   var names=PrinterSettings.InstalledPrinters.Cast<string>().ToList();printers.Items.AddRange(names.ToArray());
   var chosen=names.Contains(was)?was:null;
   if(chosen!=null)printers.SelectedItem=chosen;
   else status.Text=Ui.PickPrinter;
  }catch(Exception e){status.Text=Ui.PrinterError+e.Message;}
  UpdateButtons();
 }
 void SelectAll(bool check){
  changing=true;for(int i=0;i<list.Items.Count;i++)list.SetItemChecked(i,check);changing=false;UpdateButtons();
 }
 void UpdateButtons(){
  int n=list.CheckedItems.Count,i=list.SelectedIndex;
  original.Enabled=!busy&&labels.Count>0;save.Enabled=!busy&&n>0;print.Enabled=save.Enabled&&printers.SelectedIndex>=0;
  previous.Enabled=!busy&&i>0;next.Enabled=!busy&&i>=0&&i+1<labels.Count;
  sizeButton.Enabled=layoutButton.Enabled=logoButton.Enabled=choose.Enabled=refresh.Enabled=printers.Enabled=list.Enabled=!busy;
  none.Enabled=all.Enabled=!busy&&labels.Count>0;
  info.Text=Ui.Selected+n+" / "+labels.Count;
  print.Text=Ui.PrintChecked+Ui.Sheets(n);
  empty.Visible=labels.Count==0;
 }
 void SetBusy(bool value,string message){busy=value;status.Text=message;UseWaitCursor=value;UpdateButtons();}
 void ShowLabel(){
  var old=preview.Image;preview.Image=null;if(old!=null)old.Dispose();
  int i=list.SelectedIndex;
  if(i>=0&&i<labels.Count){var s=labels[i];preview.Image=ForDisplay(s,original.Checked);number.Text=N(i+1)+"  /  "+N(labels.Count)+Ui.SourcePage+s.Page+Ui.PageSuffix;source.Text=s.FileName;}
  else number.Text=Ui.PreviewLabel;
  UpdateButtons();
 }
 void Error(Exception ex){SetBusy(false,Ui.Failed);MessageBox.Show(this,ex.GetBaseException().Message,Ui.Shipping,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 async void OpenFiles(string[] paths){
  if(busy)return;
  if(paths==null||paths.Length==0||paths.Any(p=>!p.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))){status.Text=Ui.PdfOnly;return;}
  currentFiles=(string[])paths.Clone();
  labels.Clear();list.Items.Clear();ShowLabel();source.Text=Ui.LoadingLabels;SetBusy(true,layout.Auto?Ui.Scanning:Ui.Splitting);
  try{
   var batch=await Task.Run(()=>Reader.Read(paths,layout));
   folder=Path.GetDirectoryName(Path.GetFullPath(paths[0]));stem=Path.GetFileNameWithoutExtension(paths[0]);
   labels.AddRange(batch);list.BeginUpdate();changing=true;
   foreach(var s in labels)list.Items.Add(s,true);
   changing=false;list.EndUpdate();list.SelectedIndex=0;
   SetBusy(false,Ui.Detected+batch.Count+Ui.SelectHint);
  }catch(Exception ex){source.Text=Ui.Retry;Error(ex);}
 }
 async void Export(){
  if(busy)return;
  var picked=list.CheckedItems.Cast<Slip>().ToList();if(picked.Count==0)return;
  using(var dlg=new SaveFileDialog{Title=Ui.SaveLabels,Filter="PDF|*.pdf",InitialDirectory=folder,FileName=stem+"－"+stock.FilePart+".pdf",OverwritePrompt=false}){
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   string path=dlg.FileName;
   try{SetBusy(true,Ui.Creating);await Task.Run(()=>Output.Save(path,picked,stock));SetBusy(false,Ui.SavedCount+picked.Count+Ui.SavedName+Path.GetFileName(path));}
   catch(Exception e){Error(e);}
  }
 }
 void Send(){
  if(busy||printers.SelectedIndex<0)return;
  var picked=list.CheckedItems.Cast<Slip>().ToList();if(picked.Count==0)return;
  string printer=printers.SelectedItem.ToString();
  bool started=false;
  try{
   using(var job=Output.Prepare(printer,picked,stock)){
    if(!Identity.Confirm(this,printer,picked.Count,stock))return;
    SetBusy(true,Ui.Sending+printer+"…");status.Refresh();
    job.PrintController=new StandardPrintController();started=true;job.Print();
   }
   SelectAll(false);SetBusy(false,Ui.Sent+printer+Ui.QueueTotal+picked.Count+Ui.Cleared);
  }catch(Exception ex){if(!started){Error(ex);return;}SelectAll(false);Error(new Exception(Ui.Unconfirmed+ex.Message));}
 }
}

static class Program {
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [STAThread]static int Main(string[] args){
  try{
   EmbeddedQr.Register();
   if(args.Length>0&&args[0]=="--export"){
    bool inches=args.Length==6 && args[3]=="--in";
    if(args.Length!=3&&args.Length!=5&&!inches)return 2;
    var paper=new Stock();
    if(args.Length==5||inches){
     var culture=System.Globalization.CultureInfo.InvariantCulture;
     var style=System.Globalization.NumberStyles.AllowDecimalPoint;
     if(!decimal.TryParse(args[args.Length-2],style,culture,out paper.Width)||!decimal.TryParse(args[args.Length-1],style,culture,out paper.Height))return 2;
     if(inches){
      if(paper.Width>19.685m||paper.Height>19.685m||decimal.Round(paper.Width,3)!=paper.Width||decimal.Round(paper.Height,3)!=paper.Height)return 2;
      paper=Stock.Inches(paper.Width,paper.Height);
     }
     try{paper.Validate();}catch(InvalidDataException){return 2;}
    }
    var batch=Task.Run(()=>Reader.Read(new[]{args[1]})).GetAwaiter().GetResult();
    Output.Save(args[2],batch,paper);return 0;
   }
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   if(args.Length==1&&args[0]=="--check-window")return WindowFrame.VerifyLaunch();
   Application.Run(new LabelsForm(args));return 0;
  }catch(Exception ex){if(args.Length==0||(args[0]!="--export"&&args[0]!="--check-window"))MessageBox.Show(ex.GetBaseException().Message,Ui.Shipping);return 1;}
 }
}
