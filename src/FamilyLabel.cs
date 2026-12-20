using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using ZXing;

internal static class EmbeddedQr {
    internal static void Register(){
        AppDomain.CurrentDomain.AssemblyResolve += (sender,args)=>{
            if(new AssemblyName(args.Name).Name!="zxing")return null;
            using(var stream=typeof(EmbeddedQr).Assembly.GetManifestResourceStream("zxing.dll"))
            using(var buffer=new MemoryStream()){
                stream.CopyTo(buffer);
                return Assembly.Load(buffer.ToArray());
            }
        };
    }
}

// Only the known, upright 49-module layout can replace the original crop.
// Keep the source PNG available for custom paper and never persist QR data.
internal static class FamilyLabel {
    internal static readonly Size Canvas=new Size(812,1218);
    const int Pad=24, Width=764, Height=1170, Modules=49, Dot=6;
    static readonly Rectangle Target=new Rectangle(466,54,Modules*Dot,Modules*Dot);
    static readonly Rectangle ClearZone=Rectangle.Inflate(Target,4*Dot,4*Dot);

    static Rectangle Ink(byte[] pixels,int stride,Rectangle area,int threshold=190){
        int l=area.Right,t=area.Bottom,r=-1,b=-1;
        for(int y=area.Top;y<area.Bottom;y++)
            for(int x=area.Left;x<area.Right;x++)
                if(pixels[y*stride+x]<threshold){
                    l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x);b=Math.Max(b,y);
                }
        return r<l?Rectangle.Empty:Rectangle.FromLTRB(l,t,r+1,b+1);
    }
    static Result Read(Bitmap image,Rectangle area){
        using(var region=image.Clone(area,PixelFormat.Format32bppArgb)){
            var reader=new BarcodeReader();
            reader.Options.PossibleFormats=new[]{BarcodeFormat.QR_CODE};
            try{return reader.Decode(region);}
            catch(ArgumentException){return null;}
            catch(InvalidOperationException){return null;}
        }
    }
    static bool Known(Result result){
        if(result==null || result.RawBytes==null || result.ResultPoints.Length<3)return false;
        var fields=result.Text.Split(new[]{"||"},StringSplitOptions.None);
        return fields.Length>=13 && fields[0]=="A3" &&
               Regex.IsMatch(fields[7],@"\A[0-9]{6}\z") && Regex.IsMatch(fields[12],@"\A[0-9]{16}\z");
    }
    static bool Same(Result a,Result b){
        return Known(b) && a.Text==b.Text && a.RawBytes.SequenceEqual(b.RawBytes);
    }
    // ZXing returns finder centers in bottom-left, top-left, top-right order.
    // Check all three against measured ink edges, not just decoded text.
    static bool Aligned(Result code,Rectangle region,Rectangle ink){
        if(ink.IsEmpty || Math.Abs(ink.Width-ink.Height)>4)return false;
        var p=code.ResultPoints;
        double pitch=(ink.Width+ink.Height)/(2.0*Modules), offset=3.5*pitch, tol=Math.Max(2,pitch*.48);
        for(int i=0;i<3;i++){
            double x=i==2?ink.Right-offset:ink.Left+offset;
            double y=i==0?ink.Bottom-offset:ink.Top+offset;
            if(Math.Abs(p[i].X+region.Left-x)>tol || Math.Abs(p[i].Y+region.Top-y)>tol)return false;
        }
        return true;
    }
    static void Copy(Graphics g,Bitmap src,Rectangle from,Rectangle to){
        g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
        g.DrawImage(src,to,from,GraphicsUnit.Pixel);
    }
    // Preserve square modules in the QR band. Fit the two remaining bands to the sheet.
    static Bitmap Fit(Bitmap src,Rectangle frame,Rectangle qr){
        int gap=Math.Max(2,frame.Width/80);
        int hi=qr.Top-gap,lo=qr.Bottom+gap;
        double center=Pad+((hi+lo)*.5-frame.Top)*Height/frame.Height;
        double half=(lo-hi)*.5*Width/frame.Width;
        int start=(int)Math.Round(center-half),end=(int)Math.Round(center+half);
        if(hi<=frame.Top || lo>=frame.Bottom || start<=Pad || end>=Pad+Height)return null;
        var sheet=new Bitmap(Canvas.Width,Canvas.Height);
        using(var g=Graphics.FromImage(sheet)){
            g.Clear(Color.White);
            int[] a={frame.Top,hi,lo,frame.Bottom},b={Pad,start,end,Pad+Height};
            for(int i=0;i<3;i++)
                Copy(g,src,new Rectangle(frame.X,a[i],frame.Width,a[i+1]-a[i]),
                     new Rectangle(Pad,b[i],Width,b[i+1]-b[i]));
        }
        Threshold(sheet,new Rectangle(Point.Empty,Canvas),125);
        return sheet;
    }
    static void Threshold(Bitmap image,Rectangle area,int cutoff){
        var bits=image.LockBits(area,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        try{
            var line=new byte[area.Width*4];
            for(int y=0;y<area.Height;y++){
                IntPtr row=IntPtr.Add(bits.Scan0,y*bits.Stride);
                System.Runtime.InteropServices.Marshal.Copy(row,line,0,line.Length);
                for(int i=0;i<line.Length;i+=4)
                    line[i]=line[i+1]=line[i+2]=(byte)(line[i+1]<cutoff?0:255);
                System.Runtime.InteropServices.Marshal.Copy(line,0,row,line.Length);
            }
        }finally{image.UnlockBits(bits);}
    }
    // A lower barcode has many consecutive rows with the same bar pattern.
    // Exclude text-only sheets even when the upper QR looks familiar.
    static bool HasBars(byte[] pixels){
        for(int y=380;y<1170;y+=4){
            int changes=0,same=0;
            for(int i=y*812+32;i<y*812+780;i++){
                if(pixels[i]!=pixels[i-1])changes++;
                if(pixels[i]==pixels[i+812*14])same++;
            }
            if(changes>=32 && same>=735)return true;
        }
        return false;
    }
    internal static byte[] TryLayout(Bitmap src){
        var pixels=Reader.Grey(src);
        var frame=Ink(pixels,src.Width,new Rectangle(Point.Empty,src.Size));
        if(frame.Width<src.Width*.55 || frame.Height<src.Height*.60 ||
           frame.Height<frame.Width*1.39 || frame.Height>frame.Width*1.80)return null;
        var area=new Rectangle(frame.X+frame.Width*54/100,frame.Y+frame.Height*6/100,
                               frame.Width*45/100,frame.Height*27/100);
        var before=Read(src,area);
        if(!Known(before))return null;
        var p=before.ResultPoints;
        double step=(p[2].X-p[1].X)/(Modules-7);
        if(step<3 || step>12)return null;
        int side=(int)Math.Round(step*(Modules+2));
        var bounds=new Rectangle(area.X+(int)Math.Round(p[1].X-4.5*step),
                                 area.Y+(int)Math.Round(p[1].Y-4.5*step),side,side);
        if(!frame.Contains(bounds))return null;
        var qr=Ink(pixels,src.Width,bounds,128);
        if(!Aligned(before,area,qr))return null;
        using(var sheet=Fit(src,frame,qr)){
            if(sheet==null)return null;
            var mono=Reader.Grey(sheet);
            if(!HasBars(mono))return null;
            var title=Ink(mono,812,Rectangle.FromLTRB(32,29,780,89));
            var note=Ink(mono,812,Rectangle.FromLTRB(110,90,780,130));
            var old=Ink(mono,812,Rectangle.FromLTRB(442,130,785,372));
            if(title.Left<105 || title.Width<350 || title.Height<28 || title.Height>55 ||
               title.Bottom>=89 || title.Top<=29 || note.Left<148 || note.Width<195 ||
               note.Height<12 || note.Top<=90 || note.Bottom>=130 ||
               old.Width<125 || old.Width>246 || old.Left<490 || old.Right>=785 ||
               old.Top<=130 || old.Bottom>=372)return null;
            var region=Rectangle.Inflate(old,10,10);
            var check=Read(sheet,region);
            if(!Same(before,check) || !Aligned(check,region,old))return null;
            var newTitle=new Rectangle(39,38,401,45);
            var newNote=new Rectangle(112,95,328,31);
            using(var original=new Bitmap(sheet)){
                using(var g=Graphics.FromImage(sheet)){
                    foreach(var r in new[]{title,note,old})g.FillRectangle(Brushes.White,r);
                }
                var cleared=Reader.Grey(sheet);
                foreach(var r in new[]{ClearZone,newTitle,newNote})
                    if(!Ink(cleared,812,r).IsEmpty)return null;
                using(var g=Graphics.FromImage(sheet)){
                    Copy(g,original,title,newTitle);
                    Copy(g,original,note,newNote);
                    // Sample original module centers; never encode a new payload.
                    for(int y=0;y<Modules;y++)for(int x=0;x<Modules;x++){
                        int sx=qr.X+(int)((x+.5)*qr.Width/Modules);
                        int sy=qr.Y+(int)((y+.5)*qr.Height/Modules);
                        int dark=0;
                        for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
                            if(pixels[(sy+j)*src.Width+sx+i]<128)dark++;
                        if(dark>=5)g.FillRectangle(Brushes.Black,Target.X+x*Dot,Target.Y+y*Dot,Dot,Dot);
                    }
                }
            }
            Threshold(sheet,newTitle,148);
            Threshold(sheet,newNote,148);
            var after=Read(sheet,ClearZone);
            if(!Same(before,after) || !Aligned(after,ClearZone,Target))return null;
            using(var mem=new MemoryStream()){
                sheet.Save(mem,ImageFormat.Png);
                return mem.ToArray();
            }
        }
    }
}
