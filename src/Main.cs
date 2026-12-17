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
 public string FileName; public int Page,No,Cell; public bool FixedDirection,Finished,FullBleed; public Size EdgePixels; public byte[] Png;
 public override string ToString(){return string.Format("第 {0:00} 張　原稿第 {1} 頁",No,Page)+(Cell==0?"":"　格 "+Cell);}
 public Bitmap Image(){using(var m=new MemoryStream(Png))using(var b=new Bitmap(m))return new Bitmap(b);}
}
class Reader {
 static void Await(Windows.Foundation.IAsyncInfo op){int n=0;while(op.Status==Windows.Foundation.AsyncStatus.Started){if(++n>6000){op.Cancel();throw new TimeoutException("PDF 讀取逾時");} System.Threading.Thread.Sleep(10);}if(op.Status==Windows.Foundation.AsyncStatus.Error)throw op.ErrorCode; if(op.Status==Windows.Foundation.AsyncStatus.Canceled)throw new OperationCanceledException();}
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
   if(number<1||number>count)throw new InvalidDataException("找不到指定的 PDF 頁面。");
   using(var page=doc.GetPage((uint)(number-1))){
    double w=page.Size.Width,h=page.Size.Height;
    if(!(w>0&&h>0)||double.IsInfinity(w+h))throw new InvalidDataException("PDF 頁面大小無效。");
    int edge=final||count==1?4096:850;
    int width=(int)Math.Floor(edge*w/Math.Max(w,h));
    if(width<1||width*h/w<1)throw new InvalidDataException("PDF 頁面比例無法顯示。");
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
 bool HasCode(Rectangle a){
  int hits=0;
  for(int y=a.Top+a.Height/10;y<a.Top+a.Height*38/100;y+=3){
   int n=0;bool prev=false;
   for(int x=a.Left+a.Width/4;x<a.Left+a.Width*3/4;x++){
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
    if(dy<1.32*top.Width)continue;if(dy>1.66*top.Width)break;
    if(Math.Abs(bottom.x-top.x)>5||Math.Abs(bottom.r-top.r)>5)continue;
    if(!VLine(top.x,top.y,bottom.y)||!VLine(top.r,top.y,bottom.y))continue;
    var box=Rectangle.FromLTRB(Math.Min(top.x,bottom.x),top.y,Math.Max(top.r,bottom.r)+1,bottom.y+1);
    while(Dark(box.Left+box.Width/2,box.Bottom)&&box.Bottom<h)box.Height++;
    if(!HasCode(box))continue;
    if(!found.Any(b=>b.IntersectsWith(box)))found.Add(box);
    break;
   }
  }
  if(found.Count==0){
   int ink=0; for(int y=h/20;y<h-h/20;y++)for(int x=0;x<w;x++)if(Dark(x,y))ink++;
   if(ink>w*h*.001)throw new InvalidDataException("找不到完整交貨便外框與 QR 碼，請確認原始 PDF 版面。");
  }
  // A partially clipped last label should never silently disappear.
  foreach(var t in bars){
   if(t.Width<w*.25||found.Any(b=>b.Contains(t.x+t.Width/2,t.y)))continue;
   var test=new Rectangle(t.x,t.y,t.Width,(int)(t.Width*1.48));
   if(HasCode(test)&&VLine(t.x,t.y,Math.Min(h-1,t.y+t.Width/2)))throw new InvalidDataException("有疑似被截斷的標籤，請重新儲存完整 PDF。");
  }
  return found.OrderBy(r=>r.Top/Math.Max(1,found.Count>0?found[0].Height/2:1)).ThenBy(r=>r.Left).ToList();
 }
 public static void Fit(Graphics g,Image im,RectangleF dest){
  g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
  g.DrawImage(im,dest,new RectangleF(0,0,im.Width,im.Height),GraphicsUnit.Pixel);
 }
 byte[] Crop(Bitmap page,Rectangle b){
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
     if(page.Size.Width<1||page.Size.Height<1||page.Size.Height/page.Size.Width>(layout.Auto?4:100)||page.Size.Width/page.Size.Height>(layout.Auto?8:100))throw new InvalidDataException("不支援此頁面比例。");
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
       result.Add(new Slip{FileName=Path.GetFileName(name),No=result.Count+1,Page=(int)n+1,Png=reader.Crop(full,b)});
      }
     }
    }}catch(Exception e){throw new InvalidDataException(Path.GetFileName(name)+"，第 "+(n+1)+" 頁："+e.Message);}
   }
  }
  if(result.Count==0)throw new InvalidDataException("沒有可列印的交貨便標籤。");return result;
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
  bool full=slip.Finished && slip.FullBleed;
  using(var im=full?slip.Image():stock.Render(slip)){
   var target=PrintTarget(slip,im.Size,page,printable);
   if(full)Artwork.PaintEdge(g,im,target);else Reader.Fit(g,im,target);
  }
 }
 public static PrintDocument Prepare(string name,List<Slip> pages){return Prepare(name,pages,new Stock());}
 public static PrintDocument Prepare(string name,List<Slip> pages,Stock stock){
  stock.Validate();
  if(pages.Count==0)throw new InvalidOperationException("請先勾選標籤。");
  var job=new PrintDocument();
  try{
  job.DocumentName="jc.work "+stock.Title+" • "+pages.Count+" 張";
  job.PrinterSettings.PrinterName=name;
  if(!job.PrinterSettings.IsValid)throw new Exception("請先選擇已安裝的印表機。");
  job.PrinterSettings.Copies=1; job.OriginAtMargins=false;
  bool landscape;
  var paper=stock.Select(job.PrinterSettings.PaperSizes.Cast<PaperSize>(),out landscape);
  var settings=job.DefaultPageSettings;
  settings.PaperSize=paper;settings.Landscape=landscape;settings.Margins=new Margins(0,0,0,0);
  if(job.PrinterSettings.CanDuplex)job.PrinterSettings.Duplex=Duplex.Simplex;
  VerifyDriver(job,stock);
  int i=0;
  job.PrintPage+=(sender,e)=>{
   if(!stock.Matches(e.PageBounds.Size)){e.Cancel=true;throw new Exception("驅動程式變更了紙張尺寸，已停止送印。");}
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
    throw new Exception("驅動未提供 "+stock.Title+" 的可列印區。請先在印表機設定新增相符的紙張，或改存 PDF。");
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
  var px=stock.Pixels;
  string w=Stock.Points(stock.Width),h=Stock.Points(stock.Height);
  if(slips.Count==0)throw new InvalidOperationException("沒有選取標籤。");
  if(File.Exists(path))throw new IOException("檔案已存在，請更換檔名。");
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
 readonly CheckBox original=new CheckBox{Text="原色預覽",Checked=false,Cursor=Cursors.Hand};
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
 readonly Font normal=new Font("Microsoft JhengHei UI",10f),bold=new Font("Microsoft JhengHei UI",10f,FontStyle.Bold);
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
  AutoScaleMode=AutoScaleMode.None;Font=normal;ForeColor=dark;Text="Label Slicer｜JC.WORK";BackColor=bg;StartPosition=FormStartPosition.CenterScreen;
  var work=Screen.FromPoint(Cursor.Position).WorkingArea;
  ClientSize=new Size(902,730);MinimumSize=new Size(760,575);AllowDrop=true;
  var head=new Panel{BackColor=Color.FromArgb(14,30,34)}; Put(this,head,0,0,902,66,top|lr);
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  head.Paint+=(s,e)=>Identity.Paint(e.Graphics,18,14,38);
  Caption(head,new Label(),"Label Slicer",68,0,158,66,new Font("Segoe UI",16,FontStyle.Bold),dark,top);
  Btn(head,sizeButton,"紙張   "+stock.Title+"  ▾",373,14,202,38,Color.FromArgb(23,62,64),teal,top);
  sizeButton.AccessibleName="列印尺寸";
  sizeButton.Click+=(s,e)=>{
   if(busy)return;
   using(var editor=new StockEditor(stock,list.SelectedItem as Slip,null,null)){
    if(editor.ShowDialog(this)==DialogResult.OK)SetStock(editor.Result);
   }
  };
  Btn(head,layoutButton,"裁切範本",225,14,138,38,bg,teal,top);
  layoutButton.Click+=(s,e)=>EditLayout();
  layoutButton.Text=layout.Title;

  Btn(head,logoButton,"LOGO 列印",728,14,110,38,bg,teal,AnchorStyles.Top|AnchorStyles.Right);
  Toolbar(head,14,14,66,true);
  logoButton.Click+=(s,e)=>{
   if(busy)return;
   try{
    string file=Identity.Settings("artwork.xml");
    using(var win=new LogoForm(printers.Text,file)){win.ShowDialog(this);SetStock(win.Paper);}
   }catch(Exception err){MessageBox.Show(this,"開啟 LOGO 版面失敗："+err.Message,"LOGO 列印");}
  };
  var left=new Panel{BackColor=paper};Put(this,left,0,66,335,624,top|bottom);
  Btn(left,choose,"開啟標籤 PDF",18,16,299,42,teal,paper,top);
  Caption(left,source,"也可直接拖入一份或多份 PDF",18,61,299,32,normal,dark,top);
  Caption(left,info,"待印清單",18,100,149,32,bold,dark,top);
  Btn(left,all,"全選",182,100,62,32,bg,teal,top);Btn(left,none,"全不選",248,100,69,32,bg,teal,top);none.Font=new Font(normal.FontFamily,9);
  list.BackColor=Color.FromArgb(13,21,26);list.ForeColor=dark;list.Font=new Font(normal.FontFamily,11);
  Put(left,list,18,143,299,273,top|bottom);
  Caption(left,new Label(),"印表機",18,425,140,32,bold,dark,bottom);
  Btn(left,refresh,"重新整理",230,425,87,32,bg,teal,bottom);
  printers.DrawMode=DrawMode.OwnerDrawFixed;
  printers.DrawItem+=(o,ev)=>{
   bool selected=(ev.State & DrawItemState.Selected)!=0 && (ev.State & DrawItemState.ComboBoxEdit)==0;
   using(var b=new SolidBrush(Tea.Light?(selected?Tea.Box:Tea.Card):(selected?Color.FromArgb(19,75,74):bg)))ev.Graphics.FillRectangle(b,ev.Bounds);
   string text=ev.Index>=0?printers.Items[ev.Index].ToString():"請選擇印表機";
   TextRenderer.DrawText(ev.Graphics,text,normal,ev.Bounds,Tea.Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
  };
  printers.BackColor=bg;printers.ForeColor=dark;printers.FlatStyle=FlatStyle.Flat;printers.Font=normal;printers.DropDownWidth=390;Put(left,printers,18,465,299,32,bottom);
  Caption(left,orientation,stock.Detail,18,494,191,30,normal,Color.FromArgb(168,190,191),bottom);
  original.ForeColor=dark;Put(left,original,212,494,112,30,bottom);
  original.CheckedChanged+=(s,e)=>ShowLabel();
  Btn(left,save,"另存 PDF",18,530,299,35,bg,teal,bottom);
  Btn(left,print,"列印勾選",18,573,299,39,teal,paper,bottom);
  var right=new Panel{BackColor=bg};Put(this,right,335,66,567,624,top|bottom|lr);
  Btn(right,previous,"上一張",20,10,84,36,paper,teal,top);
  Btn(right,next,"下一張",463,10,84,36,paper,teal,AnchorStyles.Top|AnchorStyles.Right);
  Caption(right,number,"逐張預覽",107,9,353,38,bold,dark,top|lr).TextAlign=ContentAlignment.MiddleCenter;
  Put(right,preview,14,58,539,551,top|bottom|lr);
  Caption(right,empty,"拖入 PDF 開始預覽\n\n交貨便可自動裁切，其他版面請選「裁切範本」。",14,58,539,551,normal,dark,top|bottom|lr).TextAlign=ContentAlignment.MiddleCenter;
  empty.BringToFront();status.BackColor=Color.FromArgb(23,46,49);
  Caption(this,status,"開啟檔案只會預覽。按「列印」才會送到上方選定的印表機。",0,690,584,40,normal,dark,bottom|lr).Padding=new Padding(16,0,12,0);
  Tea.Add(this,584,690,318,40);
  if(work.Height<742||work.Width<914)Size=new Size(Math.Min(902,work.Width-12),Math.Min(730,work.Height-12));
  choose.Click+=(s,e)=>{using(var f=new OpenFileDialog{Title="選擇標籤 PDF",Filter="PDF 服務單|*.pdf",Multiselect=true,InitialDirectory=folder??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")})if(f.ShowDialog(this)==DialogResult.OK)OpenFiles(f.FileNames);};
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
  stock=value;sizeButton.Text="紙張   "+stock.Title+"  ▾";
  orientation.Text=stock.Detail;ShowLabel();
  status.Text="紙張 "+stock.Title+"。已保留勾選，請核對預覽和實際裝紙。";
 }
 void EditLayout(){
  if(busy)return;
  using(var dialog=new LayoutEditor(layout,currentFiles==null?null:currentFiles[0])){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   layout=dialog.Result;
   layoutButton.Text=layout.Title;
   status.Text="已套用 "+layout.Title+"。";
   if(currentFiles!=null)OpenFiles(currentFiles);
  }
 }
 void FindPrinters(){
  var was=printers.SelectedItem as string;printers.Items.Clear();
  try{
   var names=PrinterSettings.InstalledPrinters.Cast<string>().ToList();printers.Items.AddRange(names.ToArray());
   var chosen=names.Contains(was)?was:null;
   if(chosen!=null)printers.SelectedItem=chosen;
   else status.Text="請先選印表機，或直接另存 PDF。";
  }catch(Exception e){status.Text="無法列出印表機："+e.Message;}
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
  info.Text="已勾選 "+n+" / "+labels.Count;
  print.Text="列印勾選的 "+n+" 張";
  empty.Visible=labels.Count==0;
 }
 void SetBusy(bool value,string message){busy=value;status.Text=message;UseWaitCursor=value;UpdateButtons();}
 void ShowLabel(){
  var old=preview.Image;preview.Image=null;if(old!=null)old.Dispose();
  int i=list.SelectedIndex;
  if(i>=0&&i<labels.Count){var s=labels[i];preview.Image=ForDisplay(s,original.Checked);number.Text=N(i+1)+"  /  "+N(labels.Count)+"　原稿第 "+s.Page+" 頁";source.Text=s.FileName;}
  else number.Text="逐張預覽";
  UpdateButtons();
 }
 void Error(Exception ex){SetBusy(false,"未完成，請檢查訊息。");MessageBox.Show(this,ex.GetBaseException().Message,"交貨便標籤",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 async void OpenFiles(string[] paths){
  if(busy)return;
  if(paths==null||paths.Length==0||paths.Any(p=>!p.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))){status.Text="請選擇 PDF 檔案。";return;}
  currentFiles=(string[])paths.Clone();
  labels.Clear();list.Items.Clear();ShowLabel();source.Text="正在讀取服務單…";SetBusy(true,layout.Auto?"正在逐頁辨識虛線及單據外框…":"正在依範本分割各頁…");
  try{
   var batch=await Task.Run(()=>Reader.Read(paths,layout));
   folder=Path.GetDirectoryName(Path.GetFullPath(paths[0]));stem=Path.GetFileNameWithoutExtension(paths[0]);
   labels.AddRange(batch);list.BeginUpdate();changing=true;
   foreach(var s in labels)list.Items.Add(s,true);
   changing=false;list.EndUpdate();list.SelectedIndex=0;
   SetBusy(false,"已辨識 "+batch.Count+" 張。點列預覽，空白鍵切換勾選。列印及 PDF 維持白底黑字。");
  }catch(Exception ex){source.Text="請重新選擇檔案";Error(ex);}
 }
 async void Export(){
  if(busy)return;
  var picked=list.CheckedItems.Cast<Slip>().ToList();if(picked.Count==0)return;
  using(var dlg=new SaveFileDialog{Title="另存標籤 PDF",Filter="PDF|*.pdf",InitialDirectory=folder,FileName=stem+"－"+stock.FilePart+".pdf",OverwritePrompt=false}){
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   string path=dlg.FileName;
   try{SetBusy(true,"正在製作標籤 PDF…");await Task.Run(()=>Output.Save(path,picked,stock));SetBusy(false,"已另存 "+picked.Count+" 張："+Path.GetFileName(path));}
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
    SetBusy(true,"正在送往 "+printer+"…");status.Refresh();
    job.PrintController=new StandardPrintController();started=true;job.Print();
   }
   SelectAll(false);SetBusy(false,"已交給 "+printer+" 佇列，共 "+picked.Count+" 張。已清除勾選，避免重印。");
  }catch(Exception ex){if(!started){Error(ex);return;}SelectAll(false);Error(new Exception("列印未確認。重印前請先查看印表機佇列。\n"+ex.Message));}
 }
}

static class Program {
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [STAThread]static int Main(string[] args){
  try{
   if(args.Length>0&&args[0]=="--export"){
    if(args.Length!=3&&args.Length!=5)return 2;
    var paper=new Stock();
    if(args.Length==5){
     var culture=System.Globalization.CultureInfo.InvariantCulture;
     var style=System.Globalization.NumberStyles.AllowDecimalPoint;
     if(!decimal.TryParse(args[3],style,culture,out paper.Width)||!decimal.TryParse(args[4],style,culture,out paper.Height))return 2;
     try{paper.Validate();}catch(InvalidDataException){return 2;}
    }
    var batch=Task.Run(()=>Reader.Read(new[]{args[1]})).GetAwaiter().GetResult();
    Output.Save(args[2],batch,paper);return 0;
   }
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   if(args.Length==1&&args[0]=="--check-window")return WindowFrame.VerifyLaunch();
   Application.Run(new LabelsForm(args));return 0;
  }catch(Exception ex){if(args.Length==0||(args[0]!="--export"&&args[0]!="--check-window"))MessageBox.Show(ex.GetBaseException().Message,"交貨便標籤");return 1;}
 }
}
