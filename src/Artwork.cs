using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Windows.Forms;
using System.Xml.Serialization;
using System.Runtime.InteropServices;

public sealed class Artwork {
 public string Name=Ui.Sample,Device="";
 public int Speed=0,Density=-1,Angle=0,Zoom=94,Cut=145;
 public bool AutoFill;
 public decimal Bleed=1m;
 internal decimal Edge {get{return Math.Max(0m,Math.Min(3m,Bleed));}}
 internal RectangleF Layout(Stock paper,RectangleF page){return AutoFill?page:paper.Inset(page);}
 // Keep the crop and drag limits identical in the editor, stock preview, PDF and print.
 SizeF Extra(Stock paper,RectangleF area){
  if(!AutoFill || paper==null)return SizeF.Empty;
  return new SizeF(area.Width*(float)(Edge/paper.Width),area.Height*(float)(Edge/paper.Height));
 }
 public float PanX,PanY;
 // 全部以標籤的四角投影到原圖座標，旋轉後也不產生空角。
 float CoverScale(Bitmap image,RectangleF area,Stock paper,out double marginX,out double marginY){
  var extra=Extra(paper,area);
  area.Inflate(extra.Width,extra.Height);
  double t=Angle*Math.PI/180,co=Math.Abs(Math.Cos(t)),si=Math.Abs(Math.Sin(t));
  double w=area.Width*co+area.Height*si,h=area.Width*si+area.Height*co;
  double scale=Math.Max(w/image.Width,h/image.Height);
  marginX=Math.Max(0,(image.Width*scale-w)*.5);
  marginY=Math.Max(0,(image.Height*scale-h)*.5);
  return (float)scale;
 }
 public void Pan(Bitmap image,RectangleF area,float originX,float originY,int dx,int dy,Stock paper=null){
  double mx,my;CoverScale(image,area,paper,out mx,out my);
  double t=Angle*Math.PI/180,co=Math.Cos(t),si=Math.Sin(t);
  PanX=mx<.0001?0:(float)Math.Max(-1,Math.Min(1,originX+(dx*co+dy*si)/mx));
  PanY=my<.0001?0:(float)Math.Max(-1,Math.Min(1,originY+(dy*co-dx*si)/my));
 }

 public bool Negative=false;
 public float X=0,Y=0,Left=0,Top=0,Width=1,Height=1;
 public byte[] Picture;
 public void Fit(){X=0;Y=0;PanX=PanY=0;Zoom=94;}
 public void Reset(){Bleed=1m;AutoFill=false;Angle=0;Left=0;Top=0;Width=1;Height=1;Negative=false;Cut=145;Fit();}
 public static Artwork Load(string path){
  if(!File.Exists(path))return new Artwork();
  using(var s=File.OpenRead(path))
  using(var rd=System.Xml.XmlReader.Create(s,new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=100000000}))
    return (Artwork)new XmlSerializer(typeof(Artwork)).Deserialize(rd);
 }
 public void Save(string path){
  var file=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var s=File.Create(file))new XmlSerializer(typeof(Artwork)).Serialize(s,this);
   if(File.Exists(path))File.Replace(file,path,null);else File.Move(file,path);
  }finally{if(File.Exists(file))File.Delete(file);}
 }
 public Bitmap GetImage(){
  if(Picture==null)return Identity.Sample();
  using(var data=new MemoryStream(Picture))
  using(var img=Image.FromStream(data))return new Bitmap(img);
 }
 public static byte[] Import(string filename){
  using(var stream=File.OpenRead(filename))using(var im=Image.FromStream(stream,true,true)){
   if(im.PropertyIdList.Contains(0x112)){
    int v=im.GetPropertyItem(0x112).Value[0];
    if(v>=2&&v<=8)im.RotateFlip((RotateFlipType)new int[]{0,0,4,2,6,5,1,7,3}[v]);
   }
   double k=Math.Min(1,4096.0/Math.Max(im.Width,im.Height));
   using(var b=new Bitmap(Math.Max(1,(int)(im.Width*k)),Math.Max(1,(int)(im.Height*k))))
   using(var g=Graphics.FromImage(b))using(var ms=new MemoryStream()){
    g.Clear(Color.White);Reader.Fit(g,im,new RectangleF(0,0,b.Width,b.Height));b.Save(ms,ImageFormat.Png);return ms.ToArray();
   }
  }
 }
 public Bitmap Mono(Bitmap source){
  int left=Math.Max(0,(int)Math.Round(Left*source.Width)),top=Math.Max(0,(int)Math.Round(Top*source.Height));
  int w=Math.Max(1,Math.Min(source.Width-left,(int)Math.Round(Width*source.Width)));
  int h=Math.Max(1,Math.Min(source.Height-top,(int)Math.Round(Height*source.Height)));
  var b=source.Clone(new Rectangle(left,top,w,h),PixelFormat.Format32bppArgb);
  var data=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
  try{
   var a=new byte[w*4];
   for(int y=0;y<h;y++){
    var p=IntPtr.Add(data.Scan0,y*data.Stride);Marshal.Copy(p,a,0,a.Length);
    for(int j=0;j<a.Length;j+=4){
     int gray=(29*a[j]+150*a[j+1]+77*a[j+2])>>8;
     a[j]=a[j+1]=a[j+2]=(byte)((gray<Cut)^Negative?0:255);a[j+3]=255;
    }
    Marshal.Copy(a,0,p,a.Length);
   }
  }finally{b.UnlockBits(data);}
  return b;
 }
 internal static void PaintEdge(Graphics g,Bitmap image,RectangleF dest){
  // At the image boundary GDI+ otherwise interpolates against transparent pixels.
  g.InterpolationMode=InterpolationMode.HighQualityBicubic;
  g.PixelOffsetMode=PixelOffsetMode.Half;
  using(var attr=new ImageAttributes()){
   attr.SetWrapMode(WrapMode.TileFlipXY);
   var corners=new[]{new PointF(dest.Left,dest.Top),new PointF(dest.Right,dest.Top),new PointF(dest.Left,dest.Bottom)};
   g.DrawImage(image,corners,new RectangleF(0,0,image.Width,image.Height),GraphicsUnit.Pixel,attr);
  }
 }
 public void Draw(Graphics g,Bitmap mono,RectangleF area,bool display,Stock paper=null,bool extend=false){
  var saved=g.Save();
  try{
   if(!extend)g.SetClip(area,CombineMode.Intersect);
   g.FillRectangle(Brushes.White,area);
   double t=Angle*Math.PI/180,c=Math.Abs(Math.Cos(t)),s=Math.Abs(Math.Sin(t));
   float k=(float)Math.Min(area.Width/(mono.Width*c+mono.Height*s),area.Height/(mono.Width*s+mono.Height*c))*Zoom/100f;
   float dx=area.Width*X,dy=area.Height*Y;
   if(AutoFill){
    double mx,my;k=CoverScale(mono,area,paper,out mx,out my);
    dx=(float)(mx*PanX*Math.Cos(t)-my*PanY*Math.Sin(t));
    dy=(float)(mx*PanX*Math.Sin(t)+my*PanY*Math.Cos(t));
   }
   g.TranslateTransform(area.Left+area.Width*.5f+dx,area.Top+area.Height*.5f+dy);g.RotateTransform(Angle);
   var dest=new RectangleF(-mono.Width*k/2,-mono.Height*k/2,mono.Width*k,mono.Height*k);
   if(AutoFill)PaintEdge(g,mono,dest);else Reader.Fit(g,mono,dest);
   if(display){g.ResetTransform();using(var shade=new SolidBrush(Color.FromArgb(102,40,61,68)))g.FillRectangle(shade,area);}
  }finally{g.Restore(saved);}
 }
 internal Slip Make(Bitmap mono){return Make(mono,new Stock());}
 internal Slip Make(Bitmap mono,Stock paper){return Raster(mono,paper,false);}
 internal Slip MakeForPrint(Bitmap mono,Stock paper){return Raster(mono,paper,AutoFill);}
 Slip Raster(Bitmap mono,Stock paper,bool extend){
  var px=paper.Pixels;
  var page=new RectangleF(Point.Empty,px);
  var extra=extend?Extra(paper,page):SizeF.Empty;
  int x=(int)Math.Floor(extra.Width),y=(int)Math.Floor(extra.Height);
  page.Offset(x,y);
  using(var b=new Bitmap(px.Width+2*x,px.Height+2*y))using(var m=new MemoryStream()){
   using(var g=Graphics.FromImage(b)){g.Clear(Color.White);Draw(g,mono,Layout(paper,page),false,paper,extend);}
   byte[] gray;
   if(x==0 && y==0)gray=Reader.Grey(b);
   else using(var inside=b.Clone(Rectangle.Round(page),PixelFormat.Format32bppArgb))gray=Reader.Grey(inside);
   if(!gray.Any(p=>p<128))throw new Exception(Ui.Blank);
   b.Save(m,ImageFormat.Png);return new Slip{Png=m.ToArray(),Finished=true,FullBleed=AutoFill,EdgePixels=new Size(x,y),No=1,Page=1,FileName=Name};
  }
 }
}

class LogoCanvas:Control {
 public Stock Paper=Stock.Load();
 public Artwork Model;public Bitmap Source,Mono;
 public bool Trim,White;
 public RectangleF Selection;
 public Action Changed;
 Point start;float sx,sy;
 public LogoCanvas(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(10,16,20);Cursor=Cursors.SizeAll;}
 public RectangleF Area(){
  float ratio=Trim?(float)Source.Width/Source.Height:(float)(Paper.Width/Paper.Height);
  float w=Math.Max(1,Math.Min(Width-20,(Height-20)*ratio)),h=w/ratio;
  return new RectangleF((Width-w)*.5f,(Height-h)*.5f,w,h);
 }
 public void UpdateImage(){
  var b=Model.Mono(Source);if(Mono!=null)Mono.Dispose();Mono=b;Invalidate();
 }
 public void Replace(Bitmap b){if(Source!=null)Source.Dispose();Source=b;UpdateImage();}
 protected override void Dispose(bool disposing){if(disposing){if(Source!=null)Source.Dispose();if(Mono!=null)Mono.Dispose();}base.Dispose(disposing);}
 protected override void OnPaint(PaintEventArgs e){
  if(Source==null||Mono==null)return;
  var g=e.Graphics;var a=Area();
  if(!Trim){g.FillRectangle(Brushes.White,a);Model.Draw(g,Mono,Model.Layout(Paper,a),!White,Paper);}
  else{
   Reader.Fit(g,Source,a);
   var r=new RectangleF(a.X+Selection.X*a.Width,a.Y+Selection.Y*a.Height,Selection.Width*a.Width,Selection.Height*a.Height);
   var state=g.Save();g.ExcludeClip(Rectangle.Round(r));using(var mask=new SolidBrush(Color.FromArgb(175,0,10,14)))g.FillRectangle(mask,a);g.Restore(state);
   using(var pen=new Pen(Color.FromArgb(82,255,224),2)){g.DrawRectangle(pen,r.X,r.Y,r.Width,r.Height);}
  }
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left||Source==null||!Area().Contains(e.Location))return;
  Capture=true;start=e.Location;sx=Model.AutoFill?Model.PanX:Model.X;sy=Model.AutoFill?Model.PanY:Model.Y;
 }
 static float Clamp(float x,float lo,float hi){return Math.Max(lo,Math.Min(x,hi));}
 protected override void OnMouseMove(MouseEventArgs e){
  if(!Capture||e.Button!=MouseButtons.Left)return;
  var a=Area();
  if(Trim){
   float x1=Clamp((start.X-a.X)/a.Width,0,1),y1=Clamp((start.Y-a.Y)/a.Height,0,1),x2=Clamp((e.X-a.X)/a.Width,0,1),y2=Clamp((e.Y-a.Y)/a.Height,0,1);
   Selection=RectangleF.FromLTRB(Math.Min(x1,x2),Math.Min(y1,y2),Math.Max(x1,x2),Math.Max(y1,y2));
  }else{
   a=Model.Layout(Paper,a);
   if(Model.AutoFill)Model.Pan(Mono,a,sx,sy,e.X-start.X,e.Y-start.Y,Paper);else{Model.X=Clamp(sx+(e.X-start.X)/a.Width,-3,3);Model.Y=Clamp(sy+(e.Y-start.Y)/a.Height,-3,3);}
   if(Changed!=null)Changed();
  }Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){Capture=false;}
}

sealed class LogoPdfPicker:WindowFrame {
 readonly string path;
 readonly NumericUpDown page=new NumericUpDown();
 readonly PictureBox preview=new PictureBox();
 readonly Label total=new Label(),state=new Label();
 readonly Button prev=new Button(),next=new Button(),use=new Button();
 readonly System.Windows.Forms.Timer delay=new System.Windows.Forms.Timer{Interval=180};
 bool busy,updating;
 int shown;
 public byte[] Picture {get;private set;}
 public int SelectedPage {get;private set;}
 public int PageCount {get;private set;}
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr wnd,int attr,ref int val,int size);
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);int enabled=1;DwmSetWindowAttribute(Handle,20,ref enabled,4);}
 public LogoPdfPicker(string filename){
  path=filename;
  Text=Ui.PagePicker+Path.GetFileName(filename)+"｜JC.WORK";StartPosition=FormStartPosition.CenterParent;
  ShowInTaskbar=false;ShowIcon=true;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);MinimizeBox=MaximizeBox=false;
  AutoScaleMode=AutoScaleMode.None;
  Font=new Font(Ui.FontName,10);BackColor=Color.FromArgb(23,33,38);ForeColor=Color.FromArgb(224,237,236);
  int h=Math.Max(320,Math.Min(565,Screen.FromPoint(Cursor.Position).WorkingArea.Height-127));
  ClientSize=new Size(456,h);
  preview.BackColor=Color.FromArgb(10,16,20);preview.SizeMode=PictureBoxSizeMode.Zoom;
  preview.SetBounds(16,59,424,h-168);Controls.Add(preview);
  Setup(prev,Ui.PreviousPage,16,12,92);Setup(next,Ui.NextPage,295,12,92);Toolbar(this,11,12,55,false);
  page.Minimum=page.Maximum=1;page.BackColor=preview.BackColor;page.ForeColor=ForeColor;page.TextAlign=HorizontalAlignment.Center;
  page.SetBounds(128,17,90,28);Controls.Add(page);
  total.SetBounds(224,11,70,36);total.TextAlign=ContentAlignment.MiddleLeft;Controls.Add(total);
  state.SetBounds(16,h-103,424,46);state.TextAlign=ContentAlignment.MiddleCenter;Controls.Add(state);
  var cancel=new Button();Setup(cancel,Ui.Cancel,16,h-51,120);cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
  Setup(use,Ui.UsePage,146,h-51,294);use.BackColor=Color.FromArgb(77,222,199);use.ForeColor=preview.BackColor;
  AcceptButton=use;
  prev.Click+=(s,e)=>{if(page.Value>1)page.Value--;};
  next.Click+=(s,e)=>{if(page.Value<page.Maximum)page.Value++;};
  page.ValueChanged+=(s,e)=>{if(updating)return;delay.Stop();use.Enabled=false;prev.Enabled=page.Value>1;next.Enabled=page.Value<page.Maximum;state.Text=Ui.Loading;delay.Start();};
  delay.Tick+=(s,e)=>{delay.Stop();LoadPage(false);};
  use.Click+=(s,e)=>{if(shown==(int)page.Value)LoadPage(true);};
  Tea.Dialog(this);Shown+=(s,e)=>LoadPage(false);
  FormClosing+=(s,e)=>{delay.Stop();};
  page.Enabled=prev.Enabled=next.Enabled=use.Enabled=false;
 }
 void Setup(Button b,string text,int x,int y,int w){
  b.SetBounds(x,y,w,36);b.Text=text;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
  b.BackColor=preview.BackColor;b.ForeColor=Color.FromArgb(77,222,199);b.Cursor=Cursors.Hand;Controls.Add(b);
 }
 protected override void Dispose(bool disposing){
  if(disposing){delay.Dispose();if(preview.Image!=null){var img=preview.Image;preview.Image=null;img.Dispose();}}
  base.Dispose(disposing);
 }
 async void LoadPage(bool final){
  if(busy)return;
  busy=true;page.Enabled=prev.Enabled=next.Enabled=use.Enabled=false;
  int number=(int)page.Value,count=0;
  state.Text=final?Ui.LoadingSelection:Ui.Loading;
  try{
   var bmp=await System.Threading.Tasks.Task.Run(()=>Reader.LogoPage(path,number,final,out count));
   if(IsDisposed||!Visible){bmp.Dispose();return;}
   if(count==1||final){
    using(bmp)using(var m=new MemoryStream()){bmp.Save(m,ImageFormat.Png);Picture=m.ToArray();}
    SelectedPage=number;PageCount=count;DialogResult=DialogResult.OK;return;
   }
   updating=true;page.Maximum=count;updating=false;
   total.Text="/  "+count+Ui.PageSuffix;shown=number;
   var old=preview.Image;preview.Image=bmp;if(old!=null)old.Dispose();
   state.Text=Ui.PageHint;
   page.Enabled=true;prev.Enabled=number>1;next.Enabled=number<count;use.Enabled=true;
  }catch(Exception){
   if(!IsDisposed&&Visible){state.Text=Ui.PdfError;page.Enabled=page.Maximum>1;prev.Enabled=page.Value>1;next.Enabled=page.Value<page.Maximum;}
  }finally{busy=false;}
 }
}

class LogoForm:WindowFrame {
 readonly Color fg=Color.FromArgb(224,237,236),mint=Color.FromArgb(77,222,199),card=Color.FromArgb(23,33,38),bg=Color.FromArgb(10,16,20),muted=Color.FromArgb(161,185,190);
 internal Stock Paper {get{return canvas.Paper;}}
 internal Artwork model;internal LogoCanvas canvas=new LogoCanvas();
 internal ComboBox device=new ComboBox(),speed=new ComboBox(),density=new ComboBox();
 internal NumericUpDown zoom,angle,threshold,copies;
 internal CheckBox fill; Button minus,plus;Label filled,scaleTitle;NumericUpDown bleed; CheckBox negative,white;Label note,filename,hint;
 Button trim,fit,reset,apply,cancel,print,export;
 bool loading,dirty;
 string file;
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=700};
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr wnd,int attr,ref int val,int size);
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);int enabled=1;DwmSetWindowAttribute(Handle,20,ref enabled,4);}
 T Put<T>(Control parent,T item,int x,int y,int w,int h)where T:Control{
  item.SetBounds(x,y,w,h);parent.Controls.Add(item);return item;
 }
 Label Txt(Control parent,string text,int x,int y,int w,int h){
  return Put(parent,new Label{Text=text,AutoEllipsis=true,ForeColor=fg,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false},x,y,w,h);
 }
 Button Btn(Control p,string text,int x,int y,int w,int h,Action click,bool primary=false){
  var b=Put(p,new Button{Text=text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,BackColor=primary?mint:bg,ForeColor=primary?bg:mint,Font=new Font(Font,FontStyle.Bold)},x,y,w,h);
  b.FlatAppearance.BorderSize=0;if(w<=58)b.Font=new Font(Font.FontFamily,9,FontStyle.Bold);b.Click+=(o,e)=>click();return b;
 }
 NumericUpDown Field(Control p,int x,int y,int w,int min,int max,int step){
  var n=Put(p,new NumericUpDown{Minimum=min,Maximum=max,Increment=step,TextAlign=HorizontalAlignment.Center,ForeColor=fg,BackColor=bg,BorderStyle=BorderStyle.FixedSingle},x,y,w,30);
  n.ValueChanged+=(o,e)=>Edit(n==threshold);return n;
 }
 void Combo(Control p,ComboBox b,int x,int y,int w){
  b.BackColor=bg;b.ForeColor=fg;b.FlatStyle=FlatStyle.Flat;b.DropDownStyle=ComboBoxStyle.DropDownList;b.DrawMode=DrawMode.OwnerDrawFixed;b.ItemHeight=23;
  b.DrawItem+=(o,e)=>{
   var hi=(e.State&DrawItemState.Selected)!=0&&(e.State&DrawItemState.ComboBoxEdit)==0;
   using(var br=new SolidBrush(Tea.Light?(hi?Tea.Box:Tea.Card):(hi?Color.FromArgb(22,78,76):bg)))e.Graphics.FillRectangle(br,e.Bounds);
   TextRenderer.DrawText(e.Graphics,e.Index>=0?b.Items[e.Index].ToString():Ui.PrinterPrompt,Font,e.Bounds,Tea.Light?Tea.Ink:fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  };Put(p,b,x,y,w,30);
 }
 public LogoForm(string initial,string settingsFile){
  loading=true;file=settingsFile;
  Text=Ui.LogoTitle;Font=new Font(Ui.FontName,10);ForeColor=fg;BackColor=bg;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.CenterParent;
  ClientSize=new Size(890,734);MinimumSize=new Size(735,520);AllowDrop=true;
  var side=Put(this,new Panel{BackColor=card,AutoScroll=true},0,0,348,690);
  side.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom;
  var main=Put(this,new Panel{BackColor=bg},348,0,542,690);
  main.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Right;
  Txt(side,"LOGO",20,10,84,40).Font=new Font("Segoe UI",14,FontStyle.Bold);
  Button paperButton=null;
  paperButton=Btn(side,Ui.Paper+Paper.Title+"  ▾",105,10,207,38,()=>{
   using(var editor=new StockEditor(Paper,null,model,canvas.Mono)){
    if(editor.ShowDialog(this)!=DialogResult.OK)return;
    canvas.Paper=editor.Result;paperButton.Text=Ui.Paper+Paper.Title+"  ▾";
    canvas.Invalidate();note.Text=Ui.Applied+Paper.Title+Ui.Shared;
   }
  });
  paperButton.AccessibleName=Ui.PaperSize;
  var paperTip=Txt(side,Ui.PaperTip,20,51,304,25);
  paperTip.Name="logoPaperTip";paperTip.ForeColor=mint;
  Btn(side,Ui.LoadLogo,20,78,156,38,Pick,true);
  Btn(side,Ui.Sample,184,78,128,38,()=>Import(null));
  filename=Txt(side,"",20,117,293,25);filename.ForeColor=muted;
  trim=Btn(side,Ui.Crop,20,146,100,35,BeginCrop);
  fit=Btn(side,Ui.Fit,128,146,94,35,()=>{model.AutoFill=false;model.Fit();Sync();Mark();});
  reset=Btn(side,Ui.Reset,230,146,82,35,()=>{model.Reset();Sync();Mark();});
  Txt(side,Ui.Rotation,20,191,92,32);angle=Field(side,100,194,89,-180,180,1);
  Btn(side,"−90°",195,188,56,36,()=>Turn(-90));Btn(side,"+90°",255,188,57,36,()=>Turn(90));
  scaleTitle=Txt(side,Ui.Zoom,20,233,95,32);zoom=Field(side,100,236,89,5,800,5);
  minus=Btn(side,"－",195,229,56,36,()=>ScaleBy(-5));plus=Btn(side,"＋",255,229,57,36,()=>ScaleBy(5));
  bleed=Field(side,100,236,89,0,3,1);bleed.DecimalPlaces=1;bleed.Increment=.1m;bleed.AccessibleName=Ui.EdgeBleed;
  filled=Txt(side,Ui.PerEdge,199,229,116,36);filled.ForeColor=mint;filled.Font=new Font(Font.FontFamily,9);
  Txt(side,Ui.Threshold,20,276,96,32);threshold=Field(side,100,279,89,1,254,5);
  negative=Put(side,new CheckBox{Text=Ui.Invert},225,273,88,35);
  negative.CheckedChanged+=(o,e)=>Edit(true);
  Txt(side,Ui.ThresholdHint,20,311,298,24).ForeColor=muted;
  Put(side,new Panel{BackColor=Color.FromArgb(55,78,82)},20,351,292,1);
  Txt(side,Ui.Printer,20,363,116,30);Btn(side,Ui.Refresh,219,362,93,30,()=>RefreshList(device.Text));
  Combo(side,device,20,399,292);device.DropDownWidth=355;
  Txt(side,Ui.LogoSpeed,20,441,113,28);Combo(side,speed,133,440,179);
  speed.Items.AddRange(new object[]{Ui.Default,Ui.Slowest,Ui.Slow,"3","4","5",Ui.Fastest});
  Txt(side,Ui.Density,20,478,110,30);Combo(side,density,133,478,179);
  density.Items.Add(Ui.Default);
  for(int i=0;i<=15;i++)density.Items.Add(i.ToString()+(i==0?Ui.Lightest:i==15?Ui.Darkest:""));
  density.SelectedIndexChanged+=(o,e)=>{if(!loading&&density.Enabled&&density.SelectedIndex>=0){model.Density=density.SelectedIndex-1;Mark();}};
  Txt(side,Ui.Copies,20,516,110,30);copies=Field(side,133,519,179,1,99,1);
  var speedNote=Txt(side,Ui.D520Tip,20,546,302,38);speedNote.Name="driverNotice";speedNote.ForeColor=muted;speedNote.Font=new Font(Font.FontFamily,Ui.Locale=="en-US"?8.5f:9f);
  export=Btn(side,Ui.SavePdf,20,585,111,47,Export);
  print=Btn(side,Ui.PrintLogo,139,585,173,47,PrintLogo,true);
  print.Paint+=(o,e)=>{
   if(!print.Enabled){
    e.Graphics.Clear(Tea.Light?Tea.Card:Color.FromArgb(32,45,51));
    TextRenderer.DrawText(e.Graphics,print.Text,print.Font,print.ClientRectangle,Tea.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
   }
  };
  Btn(side,Ui.Back,20,641,110,36,Close);
  Tea.Add(this,0,690,890,44);
  hint=Txt(main,Ui.Drag,14,9,251,41);hint.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
  fill=Put(main,new CheckBox{Text=Ui.Fill},266,12,106,35);fill.Anchor=AnchorStyles.Right|AnchorStyles.Top;
  fill.CheckedChanged+=(o,e)=>{if(loading)return;model.AutoFill=fill.Checked;model.PanX=model.PanY=0;FillState();canvas.Invalidate();Mark();};

  white=Put(main,new CheckBox{Text=Ui.White},374,12,107,35);white.Anchor=AnchorStyles.Right|AnchorStyles.Top;
  Toolbar(main,8,11,52,true);
  white.CheckedChanged+=(o,e)=>{canvas.White=white.Checked;canvas.Invalidate();};
  Put(main,canvas,0,53,542,574);canvas.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
  canvas.Changed=Mark;canvas.MouseWheel+=(o,e)=>{if(!canvas.Trim)ScaleBy(e.Delta>0?5:-5);};
  note=Txt(main,Ui.AutoSave,20,636,502,43);note.ForeColor=muted;note.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;
  apply=Btn(main,Ui.ApplyCrop,265,635,130,38,ApplyCrop,true);cancel=Btn(main,Ui.Cancel,405,635,117,38,EndCrop);
  apply.Anchor=cancel.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
  apply.Visible=cancel.Visible=false;
  device.SelectedIndexChanged+=(o,e)=>{if(!loading){model.Device=device.Text;RefreshSpeed();Mark();}};
  speed.SelectedIndexChanged+=(o,e)=>{if(!loading&&speed.Enabled&&speed.SelectedIndex>=0){model.Speed=speed.SelectedIndex;Mark();}};
  DragEnter+=(o,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  DragDrop+=(o,e)=>{var paths=(string[])e.Data.GetData(DataFormats.FileDrop);if(paths!=null&&paths.Length>0)Import(paths[0]);};
  timer.Tick+=(o,e)=>Persist();
  FormClosing+=(o,e)=>{if(canvas.Trim){EndCrop();e.Cancel=true;return;}if(dirty&&!Persist()&&MessageBox.Show(this,Ui.Leave,"LOGO",MessageBoxButtons.YesNo)!=DialogResult.Yes)e.Cancel=true;};
  FormClosed+=(o,e)=>timer.Dispose();
  model=Artwork.Load(file);canvas.Model=model;
  using(var src=model.GetImage())canvas.Replace(new Bitmap(src));
  Sync();RefreshList(File.Exists(file)?model.Device:initial);loading=false;
  if(File.Exists(file))note.Text=Ui.Loaded;
  var area=Screen.FromPoint(Cursor.Position).WorkingArea;
  if(Height>area.Height-6)Height=area.Height-6;
 }
 void RefreshList(string preferred){
  bool was=loading;loading=true;device.Items.Clear();
  var names=PrinterSettings.InstalledPrinters.Cast<string>().ToList();device.Items.AddRange(names.ToArray());
  if(names.Contains(preferred))device.SelectedItem=preferred;

  loading=was;RefreshSpeed();
 }
 void RefreshSpeed(){
  bool was=loading;loading=true;
  speed.Enabled=density.Enabled=device.Text==LogoSpeed.Printer;
  density.SelectedIndex=density.Enabled?model.Density+1:0;
  speed.SelectedIndex=speed.Enabled?model.Speed:0;
  print.Enabled=!canvas.Trim&&device.SelectedIndex>=0;
  print.BackColor=Visible?Tea.Strong:mint;print.ForeColor=Visible?Tea.OnStrong:bg;
  loading=was;
 }
 void Turn(int delta){int v=(int)angle.Value+delta;angle.Value=v>180?v-360:v< -180?v+360:v;}
 void FillState(){
  zoom.Visible=minus.Visible=plus.Visible=!model.AutoFill;
  scaleTitle.Text=model.AutoFill?Ui.Bleed:Ui.Zoom;
  filled.Visible=bleed.Visible=model.AutoFill;
  hint.Text=model.AutoFill?Ui.DragFill:Ui.Drag;
 }

 void ScaleBy(int delta){if(model.AutoFill)return;zoom.Value=Math.Max(zoom.Minimum,Math.Min(zoom.Maximum,zoom.Value+delta));}
 void Edit(bool changeColor){
  if(loading)return;
  model.Bleed=bleed.Value;model.Zoom=(int)zoom.Value;model.Angle=(int)angle.Value;model.Cut=(int)threshold.Value;model.Negative=negative.Checked;
  print.Text=Ui.PrintCount+copies.Value;
  if(changeColor)canvas.UpdateImage();else canvas.Invalidate();
  Mark();
 }
 void Sync(){
  bool was=loading;loading=true;filename.Text=model.Picture==null?Ui.Sample:model.Name;angle.Value=model.Angle;zoom.Value=model.Zoom;bleed.Value=model.Edge;threshold.Value=model.Cut;negative.Checked=model.Negative;fill.Checked=model.AutoFill;FillState();
  canvas.UpdateImage();loading=was;
 }
 void Mark(){if(!loading){dirty=true;timer.Stop();timer.Start();if(!canvas.Trim)note.Text=Ui.Saving;}}
 internal bool Persist(){
  timer.Stop();if(!dirty)return true;
  try{model.Save(file);dirty=false;note.Text=Ui.Saved;return true;}
  catch(Exception e){note.Text=Ui.SaveFailed+e.Message;return false;}
 }
 void Pick(){
  using(var d=new OpenFileDialog{Filter=Ui.ImageFilter,Title=Ui.ChooseLogo}){
   if(d.ShowDialog(this)==DialogResult.OK)Import(d.FileName);
  }
 }
 internal void Import(string path){
  try{
   var art=new Artwork{Device=device.Text,Speed=model.Speed,Density=model.Density,AutoFill=model.AutoFill,Bleed=model.Edge};
   if(path!=null){
    art.Name=Path.GetFileName(path);
    if(String.Equals(Path.GetExtension(path),".pdf",StringComparison.OrdinalIgnoreCase)){
     using(var dialog=new LogoPdfPicker(path)){
      if(dialog.ShowDialog(this)!=DialogResult.OK)return;
      art.Picture=dialog.Picture;
      if(dialog.PageCount>1)art.Name=Ui.Page+dialog.SelectedPage+Ui.PageSeparator+art.Name;
     }
    }else art.Picture=Artwork.Import(path);
   }
   var image=art.GetImage();EndCrop();model=art;canvas.Model=art;canvas.Replace(image);Sync();Mark();
  }catch(Exception){MessageBox.Show(this,Ui.ImageError,"LOGO");}
 }
 internal void BeginCrop(){
  canvas.Trim=true;canvas.Cursor=Cursors.Cross;canvas.Selection=new RectangleF(model.Left,model.Top,model.Width,model.Height);
  hint.Text=Ui.CropHint;fill.Visible=white.Visible=false;note.Visible=false;apply.Visible=cancel.Visible=true;
  trim.Parent.Enabled=false;canvas.Invalidate();
 }
 internal void EndCrop(){
  canvas.Trim=false;canvas.Cursor=Cursors.SizeAll;FillState();fill.Visible=white.Visible=true;note.Visible=true;
  apply.Visible=cancel.Visible=false;trim.Parent.Enabled=true;canvas.Invalidate();
 }
 internal void ApplyCrop(){
  var r=canvas.Selection;
  if(r.Width*canvas.Source.Width<2||r.Height*canvas.Source.Height<2){hint.Text=Ui.CropError;return;}
  model.Left=r.X;model.Top=r.Y;model.Width=r.Width;model.Height=r.Height;
  model.Fit();EndCrop();Sync();Mark();
 }
 void Export(){
  using(var d=new SaveFileDialog{Filter="PDF|*.pdf",FileName="LOGO－"+Paper.FilePart+".pdf",OverwritePrompt=false}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   try{Output.Save(d.FileName,new List<Slip>{model.Make(canvas.Mono,Paper)},Paper);note.Text=Ui.SavedLogo+Paper.Title+" LOGO"+Ui.Stop;}
   catch(Exception e){MessageBox.Show(this,e.Message,"LOGO");}
  }
 }
 void PrintLogo(){
  if(device.SelectedIndex<0||canvas.Trim||!print.Enabled)return;
  int count=(int)copies.Value;string printer=device.Text;
  bool started=false;
  try{
   Persist();print.Enabled=false;UseWaitCursor=true;
   var slip=model.MakeForPrint(canvas.Mono,Paper);
   using(var doc=Output.Prepare(printer,Enumerable.Repeat(slip,count).ToList(),Paper)){
    if(!Identity.Confirm(this,printer,count,Paper,model.AutoFill?Ui.FullLogo+model.Edge.ToString("0.0")+" mm":null))return;
    doc.DocumentName="jc.work LOGO "+Paper.Title+" • "+Ui.Sheets(count);
    doc.PrintController=new StandardPrintController();
    LogoSpeed.Run(doc,speed.SelectedIndex,density.SelectedIndex-1,()=>{Output.VerifyDriver(doc,Paper);started=true;doc.Print();});
   }
   note.Text=Ui.Queued+printer+Ui.QueueCount+Ui.Sheets(count)+Ui.Stop;
  }catch(Exception e){MessageBox.Show(this,(started?Ui.CheckQueue:"")+e.Message,Ui.Logo,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  finally{UseWaitCursor=false;RefreshSpeed();}
 }
}
