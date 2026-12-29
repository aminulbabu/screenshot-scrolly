using System; using System.Drawing; using System.Drawing.Imaging; using System.Drawing.Text;
namespace ScreenshotScrolly { static class T {
  static Random R=new Random(5);
  static Bitmap Page(int w,int h,int kind){ var b=new Bitmap(w,h,PixelFormat.Format24bppRgb); using(var g=Graphics.FromImage(b)){ g.Clear(Color.White); g.TextRenderingHint=TextRenderingHint.AntiAlias;
    using(var f=new Font("DejaVu Sans",11)) for(int y=10,n=0;y<h-20;y+=24,n++){
      if(kind==1){ g.FillRectangle(n%2==0?Brushes.WhiteSmoke:Brushes.White,0,y,w,24); g.DrawString("same row text here   100   OK   #"+n,f,Brushes.Black,120,y); }
      else if(kind==2 && n%40>12 && n%40<20) {} 
      else { g.DrawString("Line "+n+" "+R.Next(1000000)+" lorem ipsum "+R.Next(99999),f,Brushes.Black,120,y); if(n%15==3) using(var br=new SolidBrush(Color.FromArgb(R.Next(256),R.Next(256),R.Next(256)))) g.FillRectangle(br,500,y,150,90);} } } return b; }
  static Bitmap View(Bitmap page,int pos,int H,bool head,bool foot,bool side,bool bubble,bool anim){ var b=new Bitmap(page.Width,H,PixelFormat.Format24bppRgb); using(var g=Graphics.FromImage(b)) using(var f=new Font("DejaVu Sans",11)){
    g.DrawImage(page,new Rectangle(0,0,page.Width,H),0,pos,page.Width,H,GraphicsUnit.Pixel);
    if(side){g.FillRectangle(Brushes.Gainsboro,0,0,110,H); for(int y=5;y<H;y+=30) g.DrawString("menu "+y,f,Brushes.Black,5,y);}
    if(head){g.FillRectangle(Brushes.Navy,0,0,page.Width,60); g.DrawString("HEADER",f,Brushes.White,20,20);}
    if(foot){g.FillRectangle(Brushes.DarkGreen,0,H-50,page.Width,50); g.DrawString("FOOTER",f,Brushes.White,20,H-35);}
    if(bubble){g.FillEllipse(Brushes.Red,page.Width-100,H-80,60,60);}
    if(anim){using(var br=new SolidBrush(Color.FromArgb(R.Next(256),9,9))) g.FillRectangle(br,600,200,60,40); g.DrawString(""+R.Next(99999),f,Brushes.Black,600,250);}
    using(var br=new SolidBrush(Color.Gray)) g.FillRectangle(br,page.Width-12,pos*H/page.Height,12,60);
  } return b; }
  static int bad;
  static void Run(string name,int kind,int H,bool head,bool foot,bool side,bool bubble,bool anim){
    int W=800,PH=5000; var page=Page(W,PH,kind); int pos=0,step=100,n=1,per=0,moves=0; var st=new Stitcher(); st.Add(new Frame(View(page,0,H,head,foot,side,bubble,anim)),0);
    string res="";
    for(int i=0;i<200;i++){ int np=Math.Min(PH-H,pos+n*step); var r=st.Add(new Frame(View(page,np,H,head,foot,side,bubble,anim)),n*per);
      if(r==StitchResult.Moved && st.LastShift!=np-pos) res+=" wrong@"+pos+":"+st.LastShift+"!="+(np-pos);
      if(r==StitchResult.Still && np!=pos) res+=" still@"+pos; pos=np;
      if(r!=StitchResult.Moved){ res+=" end="+r; break; } moves++;
      per=Math.Max(per,st.LastShift/n); n=Math.Max(1,Math.Min(Math.Min(6,n*2),H*45/100/per)); }
    var o=st.Finish(); int diff=0; if(o.Height==PH) for(int y=70;y<PH-(foot||bubble?100:0);y++) for(int x=120;x<W-20;x+=3){ if(anim&&x>=590&&x<720) continue; if(o.GetPixel(x,y)!=page.GetPixel(x,y)){diff++;break;} }
    bool ok=o.Height==PH&&diff==0&&res==" end=Still"; if(!ok)bad++; Console.WriteLine((ok?"PASS ":"FAIL ")+name+" height="+o.Height+" badrows="+diff+" moves="+moves+res); if(!ok){ System.IO.Directory.CreateDirectory("test-results"); o.Save("test-results/stitch_"+name+".png"); } }
  static int Main(){ var sw=System.Diagnostics.Stopwatch.StartNew();
    Run("plain",0,700,false,false,false,false,false); Run("header",0,700,true,false,false,false,false); Run("footer",0,700,true,true,false,false,false);
    Run("sidebar",0,700,true,false,true,false,false); Run("bubble",0,700,true,false,false,true,false); Run("side_bubble",0,700,true,false,true,true,false); Run("animation",0,700,true,false,false,false,true);
    Run("table",1,700,false,false,false,false,false); Run("gaps",2,700,true,true,false,false,false); Run("small",0,220,false,false,false,false,false);
    Console.WriteLine("failures "+bad+" ms "+sw.ElapsedMilliseconds); return bad; } } }
