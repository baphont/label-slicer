using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;

public sealed class Layout {
    public bool Auto = true, Turn;
    public int Columns = 2, Rows = 2;
    public decimal Left, Right, Top, Bottom, GapX, GapY;
    public string Title { get { return Auto ? "裁切範本  ·  自動" : "格線  "+Columns+" × "+Rows; } }
    public void Validate() {
        if (Columns<1 || Columns>6 || Rows<1 || Rows>6)
            throw new InvalidDataException("每邊可設 1 到 6 格。");
        foreach (decimal v in new[]{Left,Right,Top,Bottom,GapX,GapY})
            if(v<0 || v>45) throw new InvalidDataException("邊距與間距須在 0 至 45% 之間。");
        if(Left+Right+GapX*(Columns-1)>100-Columns*2 ||
           Top+Bottom+GapY*(Rows-1)>100-Rows*2)
            throw new InvalidDataException("剩餘空間不足，請縮小邊距或間距。");
    }
    int Edge(decimal percent,int pixels) {
        return (int)Math.Round(pixels*percent/100m,MidpointRounding.AwayFromZero);
    }
    public IEnumerable<Rectangle> Boxes(Size size) {
        Validate();
        decimal w=(100-Left-Right-GapX*(Columns-1))/Columns;
        decimal h=(100-Top-Bottom-GapY*(Rows-1))/Rows;
        for(int row=0;row<Rows;row++)for(int col=0;col<Columns;col++){
            decimal x=Left+col*(w+GapX), y=Top+row*(h+GapY);
            var box=Rectangle.FromLTRB(Edge(x,size.Width),Edge(y,size.Height),
                                        Edge(x+w,size.Width),Edge(y+h,size.Height));
            if(box.Width<1 || box.Height<1)throw new InvalidDataException("原稿尺寸不足。");
            yield return box;
        }
    }
    public static byte[] Frame(Bitmap page,Rectangle cell,bool turn) {
        using(var part=page.Clone(cell,PixelFormat.Format32bppArgb))
        using(var dst=new Bitmap(1600,2400))
        using(var buffer=new MemoryStream()){
            if(turn && part.Width>part.Height)part.RotateFlip(RotateFlipType.Rotate90FlipNone);
            dst.SetResolution(406.4f,406.4f);
            using(var g=Graphics.FromImage(dst)){
                g.Clear(Color.White);
                float k=Math.Min(1600f/part.Width,2400f/part.Height);
                float w=part.Width*k,h=part.Height*k;
                Reader.Fit(g,part,new RectangleF((1600-w)/2,(2400-h)/2,w,h));
            }
            dst.Save(buffer,ImageFormat.Png);return buffer.ToArray();
        }
    }
    public static Layout Load() {
        try{
            string path=Identity.Settings("layout.xml");
            if(File.Exists(path))using(var reader=XmlReader.Create(path,new XmlReaderSettings{
                XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=8192})){
                var layout=(Layout)new XmlSerializer(typeof(Layout)).Deserialize(reader);
                layout.Validate();return layout;
            }
        } catch(Exception) { /* A missing or damaged preset must not prevent auto mode. */ }
        return new Layout();
    }
    public void Save(string path){
        Validate();
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var f=File.Create(tmp))new XmlSerializer(typeof(Layout)).Serialize(f,this);
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}

internal sealed class LayoutEditor : Form {
    readonly ComboBox mode=new ComboBox();
    readonly NumericUpDown[] numbers=new NumericUpDown[8];
    readonly CheckBox rotate=new CheckBox();
    readonly Panel sheet=new Panel();
    readonly Label hint=new Label();
    readonly Button apply=new Button();
    Bitmap page;
    bool initial=true;
    internal Layout Result;
    static Color mint=Color.FromArgb(77,222,199),ink=Color.FromArgb(14,30,34);
    T Add<T>(T c,int x,int y,int w,int h) where T:Control {
        c.SetBounds(x,y,w,h);Controls.Add(c);return c;
    }
    Label Txt(string s,int x,int y,int w,int h){
        return Add(new Label{Text=s,TextAlign=ContentAlignment.MiddleLeft},x,y,w,h);
    }
    Button ActionButton(string name,int x,int w){
        return Add(new Button{Text=name,FlatStyle=FlatStyle.Flat,BackColor=mint,ForeColor=ink,Cursor=Cursors.Hand},x,447,w,40);
    }
    internal LayoutEditor(Layout current,string path) {
        Text="裁切範本   ·   jc.work";ClientSize=new Size(740,510);
        FormBorderStyle=FormBorderStyle.FixedDialog;
        StartPosition=FormStartPosition.CenterParent;MinimizeBox=MaximizeBox=false;
        BackColor=ink;ForeColor=Color.White;Font=new Font("Microsoft JhengHei UI",10);
        AutoScaleMode=AutoScaleMode.None;
        Txt("裁切範本",22,14,250,33).Font=new Font(Font.FontFamily,15,FontStyle.Bold);
        Add(mode,22,57,295,32);mode.DropDownStyle=ComboBoxStyle.DropDownList;
        mode.Items.AddRange(new object[]{"交貨便  ·  自動偵測虛線","整頁  ·  一頁一張","格線  ·  自訂欄列"});
        string[] captions={"欄數","列數","左邊距 %","右邊距 %","上邊距 %","下邊距 %","欄間距 %","列間距 %"};
        decimal[] values={current.Columns,current.Rows,current.Left,current.Right,current.Top,current.Bottom,current.GapX,current.GapY};
        for(int i=0;i<numbers.Length;i++){
            int x=22+154*(i%2),y=99+62*(i/2);
            Txt(captions[i],x,y,140,22);
            var n=Add(new NumericUpDown{Minimum=i<2?1:0,Maximum=i<2?6:45,
                DecimalPlaces=i<2?0:1,Increment=i<2?1m:.5m,Value=values[i],AccessibleName=captions[i]},x,y+24,140,28);
            numbers[i]=n;n.ValueChanged+=(s,e)=>RefreshGrid();
        }
        Add(rotate,22,347,300,27);rotate.Text="橫向格子順時針轉正";rotate.Checked=current.Turn;
        Add(hint,22,380,302,53);
        var reset=ActionButton("重設",22,80);reset.BackColor=ink;reset.ForeColor=mint;
        reset.Click+=(s,e)=>{initial=true;for(int i=0;i<8;i++)numbers[i].Value=i<2?2:0;
            rotate.Checked=false;mode.SelectedIndex=0;initial=false;RefreshGrid();};
        Add(apply,112,447,205,40);apply.Text="儲存並重新套用";apply.BackColor=mint;apply.ForeColor=ink;
        apply.FlatStyle=FlatStyle.Flat;apply.Cursor=Cursors.Hand;
        apply.Click+=(s,e)=>{
            try{Result=Read();Result.Save(Identity.Settings("layout.xml"));DialogResult=DialogResult.OK;}
            catch(Exception ex){hint.Text=ex.Message;}
        };
        Add(sheet,340,18,378,432);sheet.BackColor=Color.FromArgb(9,18,23);
        sheet.Paint+=Draw;
        var caption=Txt(path==null?"版面示意  ·  將套用至所有頁面":"載入第一頁…",340,451,375,40);
        caption.TextAlign=ContentAlignment.MiddleCenter;
        mode.SelectedIndex=current.Auto?0:(current.Columns==1&&current.Rows==1?1:2);
        mode.SelectedIndexChanged+=(s,e)=>RefreshGrid();
        rotate.CheckedChanged+=(s,e)=>RefreshGrid();initial=false;RefreshGrid();
        if(path!=null) Shown+=async (s,e)=>{
            try{
                Bitmap loaded=await Task.Run(()=>{int count;return Reader.LogoPage(path,1,false,out count);});
                if(IsDisposed||Disposing){loaded.Dispose();return;}
                page=loaded;sheet.Invalidate();caption.Text="原稿第 1 頁  ·  套用後請逐張檢查";
            }catch{if(!IsDisposed)caption.Text="無法讀取原稿，顯示版面示意";}
        };
    }
    protected override void Dispose(bool disposing){
        if(disposing&&page!=null){page.Dispose();page=null;}
        base.Dispose(disposing);
    }
    Layout Read(){
        if(mode.SelectedIndex==0)return new Layout();
        bool single=mode.SelectedIndex==1;
        var a=new Layout{Auto=false,Columns=single?1:(int)numbers[0].Value,Rows=single?1:(int)numbers[1].Value,
            Left=numbers[2].Value,Right=numbers[3].Value,Top=numbers[4].Value,Bottom=numbers[5].Value,
            GapX=single?0:numbers[6].Value,GapY=single?0:numbers[7].Value,Turn=rotate.Checked};
        a.Validate();return a;
    }
    void RefreshGrid(){
        if(initial)return;
        for(int i=0;i<8;i++)numbers[i].Enabled=mode.SelectedIndex==2 || (mode.SelectedIndex==1&&i>=2&&i<6);
        rotate.Enabled=mode.SelectedIndex>0;
        try{
            var a=Read();hint.ForeColor=mint;apply.Enabled=true;
            hint.Text=a.Auto?"依外框、條碼特徵及虛線自動裁切。":
                "每頁 "+(a.Rows*a.Columns)+" 張，先左後右。\n套用後會重設所有勾選，請取消空格。";
        }catch(Exception ex){hint.ForeColor=Color.Salmon;hint.Text=ex.Message;apply.Enabled=false;}
        sheet.Invalidate();
    }
    void Draw(object sender,PaintEventArgs e) {
        float ratio=page==null?210f/297:page.Width/(float)page.Height;
        int w=(int)Math.Min(sheet.Width-32,(sheet.Height-32)*ratio),h=(int)(w/ratio);
        int x=(sheet.Width-w)/2,y=(sheet.Height-h)/2;
        var r=new Rectangle(x,y,w,h);var g=e.Graphics;
        g.FillRectangle(Brushes.White,r);
        if(page!=null)Reader.Fit(g,page,r);
        if(!apply.Enabled||mode.SelectedIndex==0||w<55||h<55)return;
        using(var shade=new SolidBrush(Color.FromArgb(105,10,21,25)))
        using(var pen=new Pen(Color.Teal,2)){
            g.FillRectangle(shade,r);
            int i=0;
            foreach(var rect in Read().Boxes(r.Size)){
                Rectangle cell=rect;cell.Offset(x,y);
                if(page==null)g.FillRectangle(Brushes.White,cell);
                else g.DrawImage(page,cell,new RectangleF(rect.X*page.Width/(float)w,rect.Y*page.Height/(float)h,
                      rect.Width*page.Width/(float)w,rect.Height*page.Height/(float)h),GraphicsUnit.Pixel);
                g.DrawRectangle(pen,cell);i++;
                if(rect.Width>23&&rect.Height>20){
                    var badge=new Rectangle(cell.Left,cell.Top,24,20);
                    g.FillRectangle(Brushes.Teal,badge);
                    TextRenderer.DrawText(g,i.ToString(),Font,badge,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                }
            }
        }
    }
}
