using System;using System.IO;using System.Windows.Forms;using System.Drawing;using System.Threading;
class F:Form{ bool stay; public F(string t,bool s){Text=t;stay=s;StartPosition=FormStartPosition.Manual;Location=new Point(-3000,-3000);ShowInTaskbar=false;}
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override void OnFormClosing(FormClosingEventArgs e){ if(stay)e.Cancel=true; base.OnFormClosing(e);} }
class P{[STAThread]static void Main(){ var n=Path.GetFileNameWithoutExtension(Application.ExecutablePath).ToLower();
 var b=new byte[40<<20]; for(int i=0;i<b.Length;i+=4096)b[i]=(byte)(i>>12|1);
 if(n.StartsWith("win"))Application.Run(new F(n,n.Contains("save"))); else Thread.Sleep(180000); GC.KeepAlive(b);}}
