// Galeri zeminini 16:9 yapar: sayfadaki saydam kutu ve panonun renk formülünü ölçer, geniş zemine yeniden çizer.
// galerigenis temiz <sayfa1> <zemin1> <sayfa2> <kabaZemin2> <temiz2>
// galerigenis ciz <sayfa1> <zemin1> <sayfa> <zemin> <genisZemin> <cikti>
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
class R { public int w,h; public byte[] d; public R(int a,int b){w=a;h=b;d=new byte[a*b*3];}
 public R(string f){ using(var b=new Bitmap(f)){ w=b.Width;h=b.Height;d=new byte[w*h*3]; var l=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb); for(int y=0;y<h;y++)Marshal.Copy(l.Scan0+y*l.Stride,d,y*w*3,w*3); b.UnlockBits(l);} }
 public void S(string f){ using(var b=new Bitmap(w,h,PixelFormat.Format24bppRgb)){ var l=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format24bppRgb); for(int y=0;y<h;y++)Marshal.Copy(d,y*w*3,l.Scan0+y*l.Stride,w*3); b.UnlockBits(l); b.Save(f,ImageFormat.Png);} }
 public double this[int x,int y,int c]{ get{return d[(y*w+x)*3+c];} set{ d[(y*w+x)*3+c]=(byte)Math.Max(0,Math.Min(255,Math.Round(value))); } } }
class P {
 const int X0=1078,Y0=136,Y1=938; static double[,] kap; // kutu örtüsü
 static void Kap(R p,R b){ kap=new double[1070,1200]; for(int y=100;y<960;y++)for(int x=0;x<1070;x++){ double r=p[x,y,2]/Math.Max(1,b[x,y,2]); double v=(1-r)/.28; kap[x,y]=v<.15?0:v>.85?1:v; } var ko=new bool[1070]; var sa=new bool[1200]; for(int x=0;x<1070;x++){double s=0;for(int y=170;y<900;y++)s+=kap[x,y];ko[x]=s>365;} for(int y=100;y<960;y++){double s=0;for(int x=60;x<1060;x++)s+=kap[x,y];sa[y]=s>500;} for(int y=0;y<1200;y++)for(int x=0;x<1070;x++)kap[x,y]=ko[x]&&sa[y]?1:0; }
 // satır farkından arındırılmış eğim + satır sabiti
 class M { public double[] m=new double[3]; public double[,] k=new double[3,1200]; }
 static M Olc(R p,R b,Func<int,int,bool> ic,int x0,int x1,int ya,int yb){ var o=new M(); for(int c=0;c<3;c++){ double sxy=0,sxx=0; var mx=new double[1200];var my=new double[1200];var n=new int[1200];
   for(int y=ya;y<yb;y++){ for(int x=x0;x<x1;x+=2)if(ic(x,y)){n[y]++;mx[y]+=b[x,y,c];my[y]+=p[x,y,c];} if(n[y]==0)continue; mx[y]/=n[y];my[y]/=n[y]; for(int x=x0;x<x1;x+=2)if(ic(x,y)){double X=b[x,y,c]-mx[y];sxy+=X*(p[x,y,c]-my[y]);sxx+=X*X;} }
   o.m[c]=sxy/sxx; for(int y=ya;y<yb;y++){ double s=0;int N=0; for(int q=Math.Max(ya,y-12);q<=Math.Min(yb-1,y+12);q++)if(n[q]>0){s+=my[q]-o.m[c]*mx[q];N++;} o.k[c,y]=N>0?s/N:double.NaN; }
   for(int y=ya+1;y<yb;y++)if(double.IsNaN(o.k[c,y]))o.k[c,y]=o.k[c,y-1]; for(int y=yb-2;y>=ya;y--)if(double.IsNaN(o.k[c,y]))o.k[c,y]=o.k[c,y+1];
   Console.Write("{0:0.000}/{1:0} ",o.m[c],o.k[c,(ya+yb)/2]); } Console.WriteLine(); return o; }
 static bool Pic(int x,int y){return x>=1098&&x<1596&&y>=154&&y<916&&!(x<1260&&y>880);}
 static bool Kic(int x,int y){ if(x<4||x>1065||y<104||y>955)return false; for(int j=-3;j<=3;j+=3)for(int i=-3;i<=3;i+=3)if(kap[x+i,y+j]<1)return false; return true; }
 static void Main(string[] a){ var p1=new R(a[1]); var b1=new R(a[2]); Kap(p1,b1); var p=new R(a[3]); var b=new R(a[4]); var pn=Olc(p,b,Pic,1078,1600,Y0,Y1); var kt=Olc(p,b,Kic,0,1070,104,956);
  if(a[0]=="temiz"){ var o=new R(1600,1200); for(int y=0;y<1200;y++)for(int x=0;x<1600;x++)for(int c=0;c<3;c++){ double v; 
     if(x>=1070&&y>=128&&y<944) v=Pic(x,y)||(x>=1596&&y>=154&&y<916)||(x>=1098&&x<1260&&y>=154&&y<=880)?(p[x,y,c]-pn.k[c,y])/pn.m[c]:b[x,y,c];
     else { double e=0; if(x<1070&&y>=104&&y<956) for(int j=-3;j<=3;j++)for(int i=-3;i<=3;i++){int xx=Math.Max(0,Math.Min(1069,x+i));e=Math.Max(e,kap[xx,y+j]);} v= e==0||x>=1070?p[x,y,c]: Kic(x,y)?(p[x,y,c]-kt.k[c,y])/kt.m[c]:b[x,y,c]; } o[x,y,c]=v; } o.S(a[5]); return; }
  var g=new R(a[5]); var q1=Olc(p1,b1,Pic,1078,1600,Y0,Y1);
  // çizgi rengi (oran)
  var cz=new double[3]; for(int c=0;c<3;c++){ double s=0;int n=0; for(int x=1300;x<1590;x++){ double md=pn.m[c]*b[x,924,c]+pn.k[c,924]; s+=p[x,924,c]/md;n++; } cz[c]=s/n; } Console.WriteLine("cizgi {0:0.00} {1:0.00} {2:0.00}",cz[0],cz[1],cz[2]);
  var r=new R(g.w,1200); Array.Copy(g.d,r.d,r.d.Length);
  for(int y=0;y<1200;y++)for(int x=0;x<g.w;x++){ if(x<1070){ double t=kap[x,y]; if(t>0)for(int c=0;c<3;c++)r[x,y,c]=g[x,y,c]*(1-t)+t*(kt.m[c]*g[x,y,c]+kt.k[c,y]); continue; }
   if(x<X0-2||y<Y0-2||y>=Y1+1)continue; int sx=Math.Min(x,1590); // örtü ve çizgi 1. sayfadan
   double f=0,z=0; { int c=1; int yy=Math.Max(Y0,Math.Min(Y1-1,y)); double md=q1.m[c]*b1[sx,y,c]+q1.k[c,yy],bg=b1[sx,y,c],pg=p1[sx,y,c]; int ed=Math.Min(Math.Min(sx-X0,y-Y0),Y1-1-y); bool kose=sx-X0<14&&(y-Y0<14||Y1-1-y<14);
     f= ed>=3&&!kose?1:Math.Max(0,Math.Min(1,(pg-bg)/(md-bg))); 
     bool cizgi=(sx>=1087&&sx<=1094)||(y>=143&&y<=150)||(y>=921&&y<=927)||(sx<1110&&(y<165||y>905)); bool yazi=sx>1092&&sx<1260&&y>880&&y<921; double u=(1-pg/md)/(1-0.41); if(yazi||cizgi&&ed>=6)z=Math.Max(0,Math.Min(1,u<.06?0:u)); }
   for(int c=0;c<3;c++){ int yy=Math.Max(Y0,Math.Min(Y1-1,y)); double md=pn.m[c]*g[x,y,c]+pn.k[c,yy]; md*=1-z*(1-cz[c]); r[x,y,c]=g[x,y,c]*(1-f)+f*md; } }
  r.S(a[6]); } }
