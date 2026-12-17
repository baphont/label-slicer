using System;
using System.IO;
using System.Drawing.Printing;
using System.Xml;
using System.Runtime.InteropServices;
using System.Printing;
using System.Printing.Interop;
using System.Linq;
using System.Threading;
class LogoSpeed {
 public const string Printer="D520 Printer (Bluetooth)";
 const string key="DocumentOEMPrintSpeed", ink="DocumentOEMPrintDensity";
 static XmlDocument Load(PrintTicket t){
  var x=new XmlDocument();using(var s=t.GetXmlStream())x.Load(s);return x;
 }
 static XmlElement Option(XmlDocument x,string field){
  foreach(XmlElement f in x.GetElementsByTagName("Feature","*"))
   if(f.GetAttribute("name").Split(':').Last()==field)return f.SelectSingleNode("./*[local-name()='Option']") as XmlElement;
  throw new InvalidOperationException(Ui.FieldError);
 }
 static string Get(XmlDocument x,string field){return Option(x,field).GetAttribute("name").Split(':').Last();}
 static void Set(XmlDocument x,string field,string val){
  var opt=Option(x,field);string name=opt.GetAttribute("name");opt.SetAttribute("name",name.Substring(0,name.IndexOf(':')+1)+val);
 }
 static PrintTicket From(XmlDocument x){
  using(var ms=new MemoryStream()){x.Save(ms);ms.Position=0;return new PrintTicket(ms);}
 }
 static void Attach(PrintDocument job,byte[] data){
  var paper=job.DefaultPageSettings.PaperSize;bool landscape=job.DefaultPageSettings.Landscape;
  IntPtr h=GlobalAlloc(2,(UIntPtr)(uint)data.Length);if(h==IntPtr.Zero)throw new OutOfMemoryException();
  try{
   IntPtr p=GlobalLock(h);if(p==IntPtr.Zero)throw new OutOfMemoryException();
   try{Marshal.Copy(data,0,p,data.Length);}finally{GlobalUnlock(h);}
   job.PrinterSettings.SetHdevmode(h);job.DefaultPageSettings.SetHdevmode(h);
  }finally{GlobalFree(h);}
  job.PrinterSettings.Copies=1;job.DefaultPageSettings.PaperSize=paper;job.DefaultPageSettings.Landscape=landscape;job.DefaultPageSettings.Margins=new Margins(0,0,0,0);
 }
 [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
 [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);
 [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr h);
 [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags,UIntPtr size);
 internal static XmlDocument JobSettings(PrintTicketConverter conv,PrintDocument job){
  var h=job.PrinterSettings.GetHdevmode(job.DefaultPageSettings);
  try{
   var p=GlobalLock(h);if(p==IntPtr.Zero)throw new OutOfMemoryException();
   try{
    var buf=new byte[(ushort)Marshal.ReadInt16(p,68)+(ushort)Marshal.ReadInt16(p,70)]; Marshal.Copy(p,buf,0,buf.Length);
    return Load(conv.ConvertDevModeToPrintTicket(buf,PrintTicketScope.JobScope));
   }finally{GlobalUnlock(h);}
  }finally{GlobalFree(h);}
 }
 public static void Run(PrintDocument job,int level,int density,Action send){
  if(level==0&&density==-1){send();return;}
  if(level<0||level>6||density< -1||density>15||job.PrinterSettings.PrinterName!=Printer)throw new InvalidOperationException(Ui.D520Error);
  using(var gate=new Mutex(false,@"Local\jc.work.label_slicer.d520")){
   try{if(!gate.WaitOne(0))throw new InvalidOperationException(Ui.OtherLogo);}catch(AbandonedMutexException){}
   try{
    using(var server=new LocalPrintServer())using(var q=server.GetPrintQueue(Printer))
    using(var conv=new PrintTicketConverter(Printer,1)){
     q.Refresh();if(q.NumberOfJobs!=0)throw new InvalidOperationException(Ui.QueueBusy);
     var old=q.UserPrintTicket;var xml=Load(old);
     string prevS=Get(xml,key),prevD=Get(xml,ink);
     string wantS=level==0?prevS:"Option"+level, wantD=density<0?prevD:"Option"+(density+1);
     if(prevS==wantS&&prevD==wantD){send();return;}
     Set(xml,key,wantS);Set(xml,ink,wantD);
     try{
      byte[] mode=conv.ConvertPrintTicketToDevMode(From(xml),BaseDevModeType.UserDefault,PrintTicketScope.JobScope);
      Attach(job,mode);
      var real=JobSettings(conv,job);
      if(Get(real,key)!=wantS||Get(real,ink)!=wantD)throw new InvalidOperationException(Ui.DriverRejected);
      send();
     }finally{
      q.Refresh();var current=Load(q.UserPrintTicket);
      bool s=Get(current,key)==wantS&&prevS!=wantS,d=Get(current,ink)==wantD&&prevD!=wantD;
      if(s||d){
       if(s)Set(current,key,prevS);
       if(d)Set(current,ink,prevD);
       var restore=From(current);
       conv.ConvertPrintTicketToDevMode(restore,BaseDevModeType.UserDefault,PrintTicketScope.JobScope);
       q.Refresh();var restored=Load(q.UserPrintTicket);
       if((s&&Get(restored,key)!=prevS)||(d&&Get(restored,ink)!=prevD)){
        q.UserPrintTicket=restore;q.Commit();q.Refresh();restored=Load(q.UserPrintTicket);
        if((s&&Get(restored,key)!=prevS)||(d&&Get(restored,ink)!=prevD))
         throw new InvalidOperationException(Ui.RestoreFailed);
       }
      }
     }
    }
   }finally{gate.ReleaseMutex();}
  }
 }
}
