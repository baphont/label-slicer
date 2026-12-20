using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;

public sealed class Stock {
    public const decimal MmPerInch=25.4m;
    public decimal Width=4*MmPerInch, Height=6*MmPerInch, Margin;
    public static Stock Inches(decimal w,decimal h){
        return new Stock{Width=w*MmPerInch,Height=h*MmPerInch};
    }
    public static decimal ToInches(decimal mm){
        return decimal.Round(mm/MmPerInch,3,MidpointRounding.AwayFromZero);
    }
    public static Stock[] Presets(){
        return new[]{Inches(4,6),Inches(4,4),Inches(4,3),Inches(3,2),Inches(2,1.5m),Inches(2,1)};
    }
    public static Stock[] OtherSizes(){
        return new[]{Inches(4,2),Inches(4,1),Inches(3,3),Inches(3,1.5m),Inches(3,1),Inches(2.5m,1.5m),
            Inches(2.25m,1.25m),Inches(2,2),Inches(2,1.25m),Inches(1.5m,1.25m),Inches(1.5m,1),Inches(1,1)};
    }
    public bool Rotate=true;
    [XmlAttribute] public bool InchProfile;
    public void Validate(){
        foreach(decimal v in new[]{Width,Height})
            if(v<0 || v>500 || decimal.Round(v,4)!=v)
                throw new InvalidDataException(Ui.SizeFormat);
        if(Margin<0||Margin>500||decimal.Round(Margin,1)!=Margin)throw new InvalidDataException(Ui.SizeFormat);
        if(Width<5 || Height<5)throw new InvalidDataException(Ui.SizeRange);
        if(Math.Min(Width,Height)-2*Margin<1)
            throw new InvalidDataException(Ui.MarginError);
    }
    static string Num(decimal v){return v.ToString("0.####",CultureInfo.InvariantCulture);}
    public string InchText {get{return Num(ToInches(Width))+" × "+Num(ToInches(Height))+"″";}}
    public string Title {get{return InchText+" / "+MetricText;}}
    public string ButtonTitle {get{return (Title.Length<=26?Title:InchText+" /\n"+MetricText)+" ▾";}}
    internal static void StyleButton(Button button){
        button.UseCompatibleTextRendering=true;
        button.Font=new Font(Ui.FontName,12,FontStyle.Regular,GraphicsUnit.Pixel);
        button.AccessibleName=Ui.PaperSize;
    }
    public string MetricText {get{return Num(Width)+" × "+Num(Height)+" mm";}}
    public string FilePart {get{return Num(Width)+"x"+Num(Height)+"mm";}}
    public string Direction {get{return Width>Height?Ui.Landscape:Width<Height?Ui.Portrait:Ui.Square;}}
    public string Detail {get{return Direction+Ui.Margin+Num(Margin)+" mm";}}
    public static string Points(decimal v){return (v*72m/MmPerInch).ToString("0.######",CultureInfo.InvariantCulture);}
    public static int Units(decimal mm){return (int)Math.Round(mm*100/MmPerInch,MidpointRounding.AwayFromZero);}
    public Size PrintSize {get{return new Size(Units(Width),Units(Height));}}
    public Size Pixels {
        get {
            Validate();
            decimal k=Math.Min(16m,4096m/Math.Max(Width,Height));
            return new Size((int)Math.Round(Width*k),(int)Math.Round(Height*k));
        }
    }
    public RectangleF Inset(RectangleF r){
        float x=r.Width*(float)(Margin/Width),y=r.Height*(float)(Margin/Height);
        return RectangleF.Inflate(r,-x,-y);
    }
    public bool ShouldRotate(Size src){
        return Rotate && (src.Width>src.Height && Height>Width || src.Height>src.Width && Width>Height);
    }
    public static RectangleF Fit(Size src,RectangleF r){
        float k=Math.Min(r.Width/src.Width,r.Height/src.Height);
        float w=src.Width*k,h=src.Height*k;
        return new RectangleF(r.X+(r.Width-w)/2,r.Y+(r.Height-h)/2,w,h);
    }
    internal bool UseDots(Slip slip){
        return slip.FamilyDots!=null && Width==101.6m && Height==152.4m && Margin==0;
    }
    internal Bitmap Render(Slip slip){
        if(UseDots(slip))return Slip.Open(slip.FamilyDots);
        var px=Pixels;
        using(var src=slip.Image()){
            if(slip.Finished){
                if(src.Size!=px)throw new InvalidDataException(Ui.Mismatch);
                return new Bitmap(src);
            }
            if(!slip.FixedDirection && ShouldRotate(src.Size))src.RotateFlip(RotateFlipType.Rotate90FlipNone);
            var dst=new Bitmap(px.Width,px.Height);
            using(var g=Graphics.FromImage(dst)){
                g.Clear(Color.White);
                Reader.Fit(g,src,Fit(src.Size,Inset(new RectangleF(Point.Empty,px))));
            }
            return dst;
        }
    }
    public bool Matches(Size size){
        return Math.Abs(size.Width-PrintSize.Width)<=1 && Math.Abs(size.Height-PrintSize.Height)<=1;
    }
    public PaperSize Select(IEnumerable<PaperSize> options,out bool landscape){
        var sizes=options.ToList();
        landscape=false;
        var exact=PrintSize;
        var direct=sizes.FirstOrDefault(p=>p.Width==exact.Width && p.Height==exact.Height)
            ??sizes.FirstOrDefault(p=>Matches(new Size(p.Width,p.Height)));
        if(direct!=null)return direct;
        var flipped=sizes.FirstOrDefault(p=>p.Height==exact.Width && p.Width==exact.Height)
            ??sizes.FirstOrDefault(p=>Matches(new Size(p.Height,p.Width)));
        if(flipped!=null){landscape=true;return flipped;}
        return new PaperSize(FilePart,PrintSize.Width,PrintSize.Height);
    }
    public static List<Stock> History(){
        try{
            using(var r=XmlReader.Create(Identity.Settings("paper.xml"),new XmlReaderSettings{
                XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=8192})){
                var list=(List<Stock>)new XmlSerializer(typeof(List<Stock>)).Deserialize(r);
                foreach(var p in list)p.Validate();
                return list.Take(6).ToList();
            }
        }catch(Exception){return new List<Stock>();}
    }
    public static Stock Load(){
        var p=History().FirstOrDefault()??new Stock();
        // Upgrade the former default without rewriting the user's paper history.
        if(!p.InchProfile && p.Width==100 && p.Height==150 && p.Margin==0 && p.Rotate)return new Stock();
        return p;
    }
    public void Save(){
        Validate();
        var list=History().Where(p=>p.FilePart!=FilePart).Take(5).ToList();
        InchProfile=true;
        list.Insert(0,this);
        string path=Identity.Settings("paper.xml"),tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var f=File.Create(tmp))new XmlSerializer(typeof(List<Stock>)).Serialize(f,list);
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}

sealed class StockEditor:WindowFrame {
    readonly Color mint=Color.FromArgb(77,222,199),ink=Color.FromArgb(10,16,20),card=Color.FromArgb(23,33,38);
    readonly NumericUpDown wide,tall,pad;
    readonly ComboBox recent=new ComboBox();
    readonly CheckBox turn=new CheckBox();
    readonly Panel sheet=new Panel();
    readonly Label summary,warning;
    readonly Button apply;
    readonly Bitmap image;
    readonly Artwork art;
    readonly bool fixedDirection;
    readonly List<Stock> choices=new List<Stock>();
    bool loading;
    Stock selected;
    internal Stock Result;
    T Add<T>(T c,int x,int y,int w,int h)where T:Control{
        c.SetBounds(x,y,w,h);Controls.Add(c);return c;
    }
    Label TextAt(string s,int x,int y,int w,int h){
        return Add(new Label{Text=s,TextAlign=ContentAlignment.MiddleLeft},x,y,w,h);
    }
    Button Act(string s,int x,int y,int w,Action click){
        var b=Add(new Button{Text=s,Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat,BackColor=ink,ForeColor=mint},x,y,w,36);
        b.FlatAppearance.BorderSize=0;b.Click+=(o,e)=>click();return b;
    }
    NumericUpDown Field(string caption,int x,int y,int w,bool inches){
        TextAt(caption,x,y,w,24);
        var n=Add(new NumericUpDown{AccessibleName=caption,Minimum=inches?0.197m:0m,Maximum=inches?19.685m:500m,
             DecimalPlaces=inches?3:1,Increment=inches?0.125m:1m,
             TextAlign=HorizontalAlignment.Center,BackColor=ink,ForeColor=ForeColor,BorderStyle=BorderStyle.FixedSingle,
             Font=new Font(Ui.FontName,13)},x,y+29,w,34);
        n.Enter+=(o,e)=>n.Select(0,n.Text.Length);
        n.ValueChanged+=(o,e)=>RefreshStock();
        if(inches)n.TextChanged+=(o,e)=>{
            // Do not ask NumericUpDown for Value mid-keystroke: that commits partial text.
            decimal typed;
            if(!loading && n.ContainsFocus && decimal.TryParse(n.Text,out typed) &&
                typed>=n.Minimum && typed<=n.Maximum)RefreshStock(n,typed);
        };
        return n;
    }
    public StockEditor(Stock initial,Slip slip,Artwork model,Bitmap mono){
        art=model;fixedDirection=slip!=null && slip.FixedDirection;
        image=art!=null?mono:slip==null?null:slip.Image();
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text=Ui.SizeTitle;Font=new Font(Ui.FontName,10);BackColor=card;ForeColor=Color.FromArgb(224,237,236);
        StartPosition=FormStartPosition.CenterParent;
        MaximizeBox=MinimizeBox=false;AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(780,460);
        TextAt(Ui.PaperSize,22,13,156,36).Font=new Font(Font.FontFamily,15,FontStyle.Bold);
        TextAt(Ui.Units,190,18,214,28).ForeColor=mint;
        int i=0;
        foreach(var p in Stock.Presets()){
            var preset=Act(p.InchText+"\n"+p.MetricText,22+i%3*130,53+i/3*48,124,()=>UseSize(p));
            preset.Tag=p.FilePart;preset.Height=44;preset.AccessibleName=p.Title;
            preset.Font=new Font(Ui.FontName,13,FontStyle.Regular,GraphicsUnit.Pixel);i++;
        }
        recent.DropDownStyle=ComboBoxStyle.DropDownList;recent.FlatStyle=FlatStyle.Flat;recent.BackColor=ink;recent.ForeColor=ForeColor;
        recent.DropDownWidth=510;recent.DrawMode=DrawMode.OwnerDrawFixed;recent.ItemHeight=24;
        recent.DrawItem+=(o,e)=>{
            if(e.Index<0)return;
            bool hi=(e.State & DrawItemState.Selected)!=0 && (e.State & DrawItemState.ComboBoxEdit)==0;
            using(var brush=new SolidBrush(Tea.Light?(hi?Tea.Box:Tea.Card):(hi?Color.FromArgb(23,62,64):ink)))e.Graphics.FillRectangle(brush,e.Bounds);
            TextRenderer.DrawText(e.Graphics,recent.Items[e.Index].ToString(),Font,e.Bounds,ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
        };
        recent.Items.Add(Ui.RecentSizes);
        choices.AddRange(Stock.History());
        foreach(var p in choices)recent.Items.Add(Ui.Recent+p.Title+Ui.RecentMargin+p.Margin+" mm");
        int historyCount=choices.Count;
        foreach(var p in Stock.OtherSizes()){choices.Add(p);recent.Items.Add(p.Title);}
        Add(recent,22,153,384,30);recent.SelectedIndex=0;
        recent.SelectedIndexChanged+=(o,e)=>{if(recent.SelectedIndex>0){int n=recent.SelectedIndex-1;recent.SelectedIndex=0;if(n<historyCount)Set(choices[n]);else UseSize(choices[n]);}};
        wide=Field(Ui.Width+" (in)",22,194,155,true);tall=Field(Ui.Height+" (in)",251,194,155,true);
        Act("⇄",191,219,46,()=>Set(new Stock{Width=Result.Height,Height=Result.Width,Margin=pad.Value,Rotate=turn.Checked})).AccessibleName=Ui.Swap;
        pad=Field(Ui.Margins+" (mm)",22,271,155,false);pad.Enabled=art==null||!art.AutoFill;
        turn.Text=Ui.Rotate;Add(turn,195,295,212,34);turn.CheckedChanged+=(o,e)=>RefreshStock();
        turn.Enabled=art==null&&!fixedDirection;
        if(!turn.Enabled)turn.Text=art!=null?Ui.LogoAngle:Ui.CropAngle;
        TextAt(art!=null && art.AutoFill?Ui.IgnoreMargins:Ui.PaperShared,22,350,385,30).ForeColor=Color.FromArgb(168,190,191);
        Toolbar(this,8,14,50,false);TextAt(Ui.Preview,430,10,164,34);Add(sheet,430,52,328,238);sheet.BackColor=ink;sheet.Paint+=Preview;
        summary=TextAt("",430,296,328,35);summary.TextAlign=ContentAlignment.MiddleCenter;summary.ForeColor=mint;
        warning=TextAt("",430,330,328,54);warning.TextAlign=ContentAlignment.MiddleCenter;
        Act(Ui.Defaults,22,400,115,()=>Set(new Stock()));
        CancelButton=Act(Ui.Cancel,506,400,105,()=>{DialogResult=DialogResult.Cancel;});
        apply=Act(Ui.ApplySize,621,400,137,()=>{
            try{Result.Save();DialogResult=DialogResult.OK;}
            catch(Exception ex){MessageBox.Show(this,ex.Message,Ui.SizeError);}
        });
        apply.BackColor=mint;apply.ForeColor=ink;AcceptButton=apply;Set(initial);Tea.Dialog(this);
    }
    protected override void Dispose(bool disposing){
        if(disposing&&art==null&&image!=null)image.Dispose();
        base.Dispose(disposing);
    }
    void UseSize(Stock p){
        Set(new Stock{Width=p.Width,Height=p.Height,Margin=pad.Value,Rotate=turn.Checked});
    }
    void Set(Stock p){
        loading=true;selected=p;wide.Value=Stock.ToInches(p.Width);tall.Value=Stock.ToInches(p.Height);pad.Value=p.Margin;turn.Checked=p.Rotate;loading=false;RefreshStock();
    }
    static decimal Dimension(decimal value,decimal original){
        // Untouched metric dimensions must survive margin changes and two swaps exactly.
        decimal inches=decimal.Round(value,3,MidpointRounding.AwayFromZero);
        return inches==Stock.ToInches(original)?original:inches*Stock.MmPerInch;
    }
    void RefreshStock(NumericUpDown editing=null,decimal typed=0){
        if(loading)return;
        Result=new Stock{
            Width=Dimension(editing==wide?typed:wide.Value,selected.Width),
            Height=Dimension(editing==tall?typed:tall.Value,selected.Height),
            Margin=decimal.Round(pad.Value,1),Rotate=turn.Checked
        };
        foreach(var b in Controls.OfType<Button>().Where(b=>b.Tag!=null)){
            bool chosen=(string)b.Tag==Result.FilePart;
            b.BackColor=Tea.Light?Tea.Box:chosen?Color.FromArgb(23,72,69):ink;
            b.FlatAppearance.BorderColor=Tea.Accent;b.FlatAppearance.BorderSize=chosen?1:0;
        }
        summary.Text=Result.Title.Length>30?Result.InchText+" /\n"+Result.MetricText:Result.Direction+"   ·   "+Result.Title;
        try{
            Result.Validate();apply.Enabled=true;warning.ForeColor=ForeColor;
            warning.Text=image==null?Ui.Diagram:art!=null?Ui.WidthTip:
                (!fixedDirection&&Result.ShouldRotate(image.Size)?Ui.Turn:"")+Ui.BarcodeHint;
        }catch(InvalidDataException e){apply.Enabled=false;warning.ForeColor=Color.Salmon;warning.Text=e.Message;}
        sheet.Invalidate();
    }
    void Preview(object sender,PaintEventArgs e){
        if(Result==null||!apply.Enabled)return;
        var g=e.Graphics;
        var page=Stock.Fit(Result.Pixels,new RectangleF(18,18,sheet.Width-36,sheet.Height-36));
        g.FillRectangle(Brushes.White,page);var inner=Result.Inset(page);
        if(art!=null)art.Draw(g,image,art.Layout(Result,page),false,Result);
        else if(image!=null){
            if(!fixedDirection&&Result.ShouldRotate(image.Size)){
                g.TranslateTransform(inner.Right,inner.Y);g.RotateTransform(90);
                inner=new RectangleF(0,0,inner.Height,inner.Width);
            }
            Reader.Fit(g,image,Stock.Fit(image.Size,inner));
        }else{
            using(var pen=new Pen(Color.Teal,2)){pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
                g.DrawRectangle(pen,inner.X,inner.Y,inner.Width,inner.Height);}
        }
    }
}
