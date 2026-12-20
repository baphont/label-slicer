using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ZXing;
using ZXing.QrCode;

internal static class FamilyTests {
    static string Payload(int n){
        return (n==6?"ZZ":"A3")+"||VOID||SAMPLE||NOT FOR SHIPPING||X||X||X||000000||A||B||C||D||"+n.ToString("D16");
    }
    static void Text(Graphics g,string label,Rectangle rect){
        using(var font=new Font("Arial",52,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
            path.AddString(label,font.FontFamily,(int)font.Style,font.Size,Point.Empty,StringFormat.GenericTypographic);
            var box=path.GetBounds();
            using(var tx=new System.Drawing.Drawing2D.Matrix(rect.Width/box.Width,0,0,rect.Height/box.Height,
                     rect.Left-box.Left*rect.Width/box.Width,rect.Top-box.Top*rect.Height/box.Height)){
                path.Transform(tx);g.FillPath(Brushes.Black,path);
            }
        }
    }
    static void Draw(Graphics g,int n){
        using(var pen=new Pen(Color.Black,2))g.DrawRectangle(pen,25,25,762,1168);
        Text(g,"VOID  SAMPLE  "+n,new Rectangle(165,40,480,39));
        Text(g,"TEST ONLY - DO NOT SHIP",new Rectangle(224,98,365,22));
        Text(g,"SAMPLE",new Rectangle(65,182,260,33));
        if(n==5)Text(g,"LONG TEXT MUST STAY",new Rectangle(52,248,445,28));
        if(n==8)g.FillRectangle(Brushes.Black,449,89,10,5);
        int version=n==7?7:8, side=(17+4*version)*4;
        var writer=new BarcodeWriter{Format=BarcodeFormat.QR_CODE,
            Options=new QrCodeEncodingOptions{QrVersion=version,Width=side,Height=side,Margin=0}};
        using(var qr=writer.Write(Payload(n)))g.DrawImageUnscaled(qr,530,148);
        using(var pen=new Pen(Color.Black,2))g.DrawLine(pen,25,390,785,390);
        if(n==9)return;
        var linear=new BarcodeWriter{Format=BarcodeFormat.CODE_128,
            Options=new ZXing.Common.EncodingOptions{Width=640,Height=104,PureBarcode=true,Margin=24}};
        using(var bars=linear.Write("VOID-"+n))g.DrawImageUnscaled(bars,86,444);
        Text(g,"VOID-"+n,new Rectangle(280,566,252,35));
        Text(g,"SYNTHETIC LABEL",new Rectangle(109,765,585,60));
        Text(g,"TEST",new Rectangle(255,947,300,86));
    }
    static Slip Sheet(int start,bool four){
        int k=four?2:1;
        using(var b=new Bitmap(812*k,1218*k))
        using(var m=new MemoryStream()){
            using(var g=Graphics.FromImage(b)){
                g.Clear(Color.White);
                for(int j=0;j<k*k;j++){
                    var state=g.Save();
                    g.TranslateTransform(j%k*812,j/k*1218);
                    Draw(g,start+j);g.Restore(state);
                }
            }
            b.Save(m,ImageFormat.Png);
            return new Slip{Png=m.ToArray()};
        }
    }
    static List<Slip> Load(string file,Layout layout=null){
        return Task.Run(()=>Reader.Read(new[]{file},layout??new Layout())).GetAwaiter().GetResult();
    }
    static string Decode(Bitmap image,BarcodeFormat format){
        var reader=new BarcodeReader();
        reader.Options.PossibleFormats=new[]{format};
        var result=reader.Decode(image);
        return result==null?null:result.Text;
    }
    static bool ModulesMatch(Bitmap image,int n){
        var pixels=Reader.Grey(image);
        var matrix=new QRCodeWriter().encode(Payload(n),BarcodeFormat.QR_CODE,49,49,
            new Dictionary<EncodeHintType,object>{{EncodeHintType.QR_VERSION,8},{EncodeHintType.MARGIN,0}});
        for(int y=30;y<372;y++)for(int x=442;x<784;x++){
            bool ink=x>=466 && x<760 && y>=54 && y<348 && matrix[(x-466)/6,(y-54)/6];
            if(pixels[y*812+x]!=(ink?0:255))return false;
        }
        return true;
    }
    internal static void Run(string dir,Slip other,Action<bool,string> check){
        var paper=new Stock();
        string one=Path.Combine(dir,"single.pdf"),many=Path.Combine(dir,"four.pdf"),
               unknown=Path.Combine(dir,"fallback.pdf"),mixed=Path.Combine(dir,"mixed.pdf");
        Output.Save(one,new List<Slip>{Sheet(1,false)});
        Output.Save(many,new List<Slip>{Sheet(1,true)});
        Output.Save(unknown,new List<Slip>{Sheet(5,true)});
        var single=Load(one);
        check(single.Count==1 && single[0].FamilyDots!=null,"single right-hand QR recognized");
        var batch=Load(many);
        check(batch.Count==4,"four right-hand labels on one sheet");
        for(int i=0;i<4;i++){
            var slip=batch[i];int n=i+1;
            check(slip.FamilyDots!=null,"known layout "+n);
            using(var raw=slip.Image())
            using(var b=paper.Render(slip)){
                check(b.Size==new Size(812,1218) && ModulesMatch(b,n),"exact 49 x 49 grid, six dots and quiet zone "+n);
                check(Decode(raw,BarcodeFormat.QR_CODE)==Payload(n) && Decode(b,BarcodeFormat.QR_CODE)==Payload(n),"QR payload unchanged "+n);
                check(Decode(raw,BarcodeFormat.CODE_128)=="VOID-"+n && Decode(b,BarcodeFormat.CODE_128)=="VOID-"+n,"lower Code 128 unchanged "+n);
                if(i!=0)continue;
                raw.Save(Path.Combine(dir,"original.png"));
                b.Save(Path.Combine(dir,"dots.png"));
                using(var print=new Bitmap(812,1218)){
                    print.SetResolution(203,203);
                    using(var g=Graphics.FromImage(print))Output.DrawPage(g,slip,paper,new Size(400,600),new RectangleF(0,0,400,600));
                    check(Reader.Grey(print).SequenceEqual(Reader.Grey(b)),"203 dpi direct draw identical to preview");
                }
                var px=Reader.Grey(b);
                check(!px.Where((v,j)=>j%812<24||j%812>=788||j/812<24||j/812>=1194).Any(v=>v!=255)
                      && px[25*812+25]==0,"24-dot paper margin");
            }
        }
        using(var noBars=Sheet(9,false).Image())
            check(FamilyLabel.TryLayout(noBars)==null,"missing lower barcode keeps original");
        using(var nonFull=new Bitmap(812,1218)){
            nonFull.SetResolution(203,203);
            using(var g=Graphics.FromImage(nonFull)){
                g.Clear(Color.White);
                // PrintDocument uses hundredths of an inch from the printable origin.
                // Memory bitmaps otherwise interpret Display units as single pixels.
                g.PageUnit=GraphicsUnit.Pixel;
                g.TranslateTransform(20.3f,20.3f);
                g.ScaleTransform(2.03f,2.03f);
                Output.DrawPage(g,batch[0],paper,new Size(400,600),new RectangleF(10,10,380,580));
            }
            check(Decode(nonFull,BarcodeFormat.QR_CODE)==Payload(1) && nonFull.GetPixel(25,25).G==255 && Enumerable.Range(52,4).Any(y=>nonFull.GetPixel(160,y).G<128),
                  "non-borderless driver fits printable area");
        }
        var fallbacks=Load(unknown);
        check(fallbacks.Count==4 && fallbacks.All(s=>s.FamilyDots==null),"long text, unrelated QR, different grid, stray ink keep original");
        for(int i=0;i<4;i++)using(var b=paper.Render(fallbacks[i]))
            check(Decode(b,BarcodeFormat.QR_CODE)==Payload(i+5),"original fallback QR "+(i+5));
        check(Load(one,new Layout{Auto=false,Rows=1,Columns=1})[0].FamilyDots==null,"manual mode unchanged");
        foreach(var custom in new[]{Stock.Inches(3,2),new Stock{Margin=2}})
            using(var b=custom.Render(batch[0]))using(var original=custom.Render(new Slip{Png=batch[0].Png}))
                check(Reader.Grey(b).SequenceEqual(Reader.Grey(original)),"custom size or margin keeps original");
        Output.Save(mixed,new List<Slip>{batch[1],other,batch[0]});
        int pages;
        for(int i=1;i<=3;i+=2){
            int page=i;
            using(var b=Task.Run(()=>Reader.LogoPage(mixed,page,true,out pages)).GetAwaiter().GetResult()){
                check(Decode(b,BarcodeFormat.QR_CODE)==Payload(i==1?2:1),"mixed PDF re-read QR page "+page);
                check(Decode(b,BarcodeFormat.CODE_128)=="VOID-"+(i==1?2:1),"mixed PDF re-read barcode page "+page);
            }
        }
        var pdf=System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(mixed));
        check(pdf.Split(new[]{"/Width 812 /Height 1218 "},StringSplitOptions.None).Length==3 &&
              pdf.Contains("/Width "+paper.Pixels.Width+" /Height "+paper.Pixels.Height+" "),"mixed raster dimensions per page");
    }
}
