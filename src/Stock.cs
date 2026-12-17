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
    public decimal Width=100, Height=150, Margin;
    public bool Rotate=true;
    public void Validate(){
        foreach(decimal v in new[]{Width,Height,Margin})
            if(v<0 || v>500 || decimal.Round(v,1)!=v)
                throw new InvalidDataException("尺寸須在範圍內，最多一位小數。");
        if(Width<5 || Height<5)throw new InvalidDataException("寬、高各為 5 到 500 mm。");
        if(Math.Min(Width,Height)-2*Margin<1)
            throw new InvalidDataException("留白過大，請至少保留 1 mm 內容。");
    }
    static string Num(decimal v){return v.ToString("0.#",CultureInfo.InvariantCulture);}
    public string Title {get{return Num(Width)+" × "+Num(Height)+" mm";}}
    public string FilePart {get{return Num(Width)+"x"+Num(Height)+"mm";}}
    public string Direction {get{return Width>Height?"橫式":Width<Height?"直式":"正方形";}}
    public string Detail {get{return Direction+"  ·  留白 "+Num(Margin)+" mm";}}
    public static string Points(decimal v){return (v*72m/25.4m).ToString("0.######",CultureInfo.InvariantCulture);}
    public static int Units(decimal mm){return (int)Math.Round(mm*100/25.4m,MidpointRounding.AwayFromZero);}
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
    internal Bitmap Render(Slip slip){
        var px=Pixels;
        using(var src=slip.Image()){
            if(slip.Finished){
                if(src.Size!=px)throw new InvalidDataException("圖案與紙張尺寸不同，請重新預覽。");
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
        var direct=sizes.FirstOrDefault(p=>Matches(new Size(p.Width,p.Height)));
        if(direct!=null)return direct;
        var flipped=sizes.FirstOrDefault(p=>Matches(new Size(p.Height,p.Width)));
        if(flipped!=null){landscape=true;return flipped;}
        return new PaperSize(Title,PrintSize.Width,PrintSize.Height);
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
    public static Stock Load(){return History().FirstOrDefault()??new Stock();}
    public void Save(){
        Validate();
        var list=History().Where(p=>p.FilePart!=FilePart).Take(5).ToList();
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
    NumericUpDown Field(string caption,int x,int y,int w,decimal min){
        TextAt(caption,x,y,w,24);
        var n=Add(new NumericUpDown{AccessibleName=caption,Minimum=min,Maximum=500,DecimalPlaces=1,Increment=1,
             TextAlign=HorizontalAlignment.Center,BackColor=ink,ForeColor=ForeColor,BorderStyle=BorderStyle.FixedSingle,
             Font=new Font("Segoe UI",13)},x,y+29,w,34);
        n.Enter+=(o,e)=>n.Select(0,n.Text.Length);
        n.ValueChanged+=(o,e)=>RefreshStock();return n;
    }
    public StockEditor(Stock initial,Slip slip,Artwork model,Bitmap mono){
        art=model;fixedDirection=slip!=null && slip.FixedDirection;
        image=art!=null?mono:slip==null?null:slip.Image();
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="列印尺寸｜JC.WORK";Font=new Font("Microsoft JhengHei UI",10);BackColor=card;ForeColor=Color.FromArgb(224,237,236);
        StartPosition=FormStartPosition.CenterParent;
        MaximizeBox=MinimizeBox=false;AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(690,460);
        TextAt("列印尺寸",22,13,156,36).Font=new Font(Font.FontFamily,15,FontStyle.Bold);
        TextAt("單位  mm",230,18,90,28).ForeColor=mint;
        int i=0;
        foreach(var pair in new[]{new[]{100,150},new[]{100,100},new[]{80,50},new[]{60,40},new[]{50,30},new[]{40,30}}){
            var p=new Stock{Width=pair[0],Height=pair[1]};
            Act(p.Title.Replace(" mm",""),22+i%3*100,60+i/3*42,94,()=>UseSize(p)).Tag=p.FilePart;i++;
        }
        recent.DropDownStyle=ComboBoxStyle.DropDownList;recent.FlatStyle=FlatStyle.Flat;recent.BackColor=ink;recent.ForeColor=ForeColor;
        recent.DrawMode=DrawMode.OwnerDrawFixed;recent.ItemHeight=24;
        recent.DrawItem+=(o,e)=>{
            if(e.Index<0)return;
            bool hi=(e.State & DrawItemState.Selected)!=0 && (e.State & DrawItemState.ComboBoxEdit)==0;
            using(var brush=new SolidBrush(Tea.Light?(hi?Tea.Box:Tea.Card):(hi?Color.FromArgb(23,62,64):ink)))e.Graphics.FillRectangle(brush,e.Bounds);
            TextRenderer.DrawText(e.Graphics,recent.Items[e.Index].ToString(),Font,e.Bounds,ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
        };
        recent.Items.Add("最近使用與其他紙張…");
        choices.AddRange(Stock.History());
        foreach(var p in choices)recent.Items.Add("最近   "+p.Title+"   留白 "+p.Margin+" mm");
        int historyCount=choices.Count;
        choices.Add(new Stock{Width=101.6m,Height=152.4m});recent.Items.Add("4 × 6 吋   ·   101.6 × 152.4 mm");
        choices.Add(new Stock{Width=105,Height=148});recent.Items.Add("A6   ·   105 × 148 mm");
        choices.Add(new Stock{Width=210,Height=297});recent.Items.Add("A4   ·   210 × 297 mm");
        Add(recent,22,153,294,30);recent.SelectedIndex=0;
        recent.SelectedIndexChanged+=(o,e)=>{if(recent.SelectedIndex>0){int n=recent.SelectedIndex-1;recent.SelectedIndex=0;if(n<historyCount)Set(choices[n]);else UseSize(choices[n]);}};
        wide=Field("寬度",22,194,115,5);tall=Field("高度",201,194,115,5);
        Act("⇄",146,219,46,()=>Set(new Stock{Width=tall.Value,Height=wide.Value,Margin=pad.Value,Rotate=turn.Checked})).AccessibleName="交換寬高";
        pad=Field("四邊留白",22,271,115,0);pad.Enabled=art==null||!art.AutoFill;
        turn.Text="自動旋轉標籤";Add(turn,155,295,169,34);turn.CheckedChanged+=(o,e)=>RefreshStock();
        turn.Enabled=art==null&&!fixedDirection;
        if(!turn.Enabled)turn.Text=art!=null?"沿用 LOGO 角度":"沿用裁切方向";
        TextAt(art!=null && art.AutoFill?"LOGO 自動鋪滿會忽略四邊留白。":"標籤與 LOGO 共用紙張。",22,350,300,30).ForeColor=Color.FromArgb(168,190,191);
        Toolbar(this,8,14,50,false);TextAt("預覽",340,10,164,34);Add(sheet,340,52,328,238);sheet.BackColor=ink;sheet.Paint+=Preview;
        summary=TextAt("",340,296,328,35);summary.TextAlign=ContentAlignment.MiddleCenter;summary.ForeColor=mint;
        warning=TextAt("",340,330,328,54);warning.TextAlign=ContentAlignment.MiddleCenter;
        Act("恢復預設",22,400,115,()=>Set(new Stock()));
        CancelButton=Act("取消",416,400,105,()=>{DialogResult=DialogResult.Cancel;});
        apply=Act("套用尺寸",531,400,137,()=>{
            try{Result.Save();DialogResult=DialogResult.OK;}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"無法儲存尺寸");}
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
        loading=true;wide.Value=p.Width;tall.Value=p.Height;pad.Value=p.Margin;turn.Checked=p.Rotate;loading=false;RefreshStock();
    }
    void RefreshStock(){
        if(loading)return;
        Result=new Stock{Width=decimal.Round(wide.Value,1),Height=decimal.Round(tall.Value,1),Margin=decimal.Round(pad.Value,1),Rotate=turn.Checked};
        foreach(var b in Controls.OfType<Button>().Where(b=>b.Tag!=null)){
            bool chosen=(string)b.Tag==Result.FilePart;
            b.BackColor=Tea.Light?Tea.Box:chosen?Color.FromArgb(23,72,69):ink;
            b.FlatAppearance.BorderColor=Tea.Accent;b.FlatAppearance.BorderSize=chosen?1:0;
        }
        summary.Text=Result.Direction+"   ·   "+Result.Title;
        try{
            Result.Validate();apply.Enabled=true;warning.ForeColor=ForeColor;
            warning.Text=image==null?"示意圖  ·  虛線內為可排版範圍":art!=null?"右側有白邊，可試著將寬度加大 3～5 mm。\n紙張尺寸會同步套用至標籤。":
                (!fixedDirection&&Result.ShouldRotate(image.Size)?"旋轉 90°  ·  ":"")+"等比例置中，請核對條碼大小。";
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
