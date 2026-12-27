using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Media;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;

// Short, original GDI+ animation. The existing app stays underneath the white
// veil; no browser, external player, network fetch or video codec is involved.
sealed class StartupIntro : Form {
 internal const double VeilStart=5.35, VeilOpen=5.72, Duration=6.9;
 readonly Form application;
 readonly Image background;
 readonly Bitmap logo, backgroundGold;
 readonly byte[] backgroundGoldAlpha, backgroundGoldPixels;
 const int GlowWidth=1100, GlowHeight=740;
 readonly Stopwatch clock=new Stopwatch();
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=16 };
 SoundPlayer sound;
 Stream soundStream;
 bool finished;
 double frameTime;

 internal StartupIntro(Form owner,Image logoImage,Image backdrop) {
  application=owner; background=backdrop; logo=RoundLogo(logoImage);
  backgroundGold=CreateBackgroundGlow(backdrop,out backgroundGoldAlpha,out backgroundGoldPixels);
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
  StartPosition=FormStartPosition.Manual;Bounds=owner.Bounds;
  BackColor=Color.FromArgb(4,19,41);DoubleBuffered=true;KeyPreview=true;
  SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
  AccessibleName="Abertura do XCIPTV-PC. Pressione Esc para pular.";
  timer.Tick+=(s,e)=>TickAnimation();
  application.LocationChanged+=FollowOwner;application.SizeChanged+=FollowOwner;
 }

 internal static double Clamp(double value) { return Math.Max(0,Math.Min(1,value)); }
 static double Ease(double value) { value=Clamp(value);return value*value*(3-2*value); }
 internal static double VeilOpacity(double seconds) { return 1-Ease((seconds-VeilOpen)/(Duration-VeilOpen)); }

 static Bitmap RoundLogo(Image source) {
  var result=new Bitmap(512,512,PixelFormat.Format32bppPArgb);
  using(var graphics=Graphics.FromImage(result))using(var circle=new GraphicsPath()) {
   graphics.Clear(Color.Transparent);graphics.SmoothingMode=SmoothingMode.AntiAlias;
   graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
   circle.AddEllipse(1,1,510,510);graphics.SetClip(circle);
   // The supplied logo has a solid blue square around its circular mark.
   var crop=new RectangleF(source.Width*.115f,source.Height*.132f,source.Width*.768f,source.Height*.748f);
   graphics.DrawImage(source,new RectangleF(0,0,512,512),crop,GraphicsUnit.Pixel);
  }
  return result;
 }

 protected override void OnShown(EventArgs e) {
  base.OnShown(e);
  application.Opacity=1;
  clock.Start();timer.Start();
  try {
   soundStream=Assembly.GetExecutingAssembly().GetManifestResourceStream("StartupSound");
   if(soundStream!=null) {sound=new SoundPlayer(soundStream);sound.Load();sound.Play();}
  } catch { StopSound(); }
 }

 void FollowOwner(object sender,EventArgs e) { if(!finished && !IsDisposed)Bounds=application.Bounds; }
 void TickAnimation() {
  frameTime=clock.Elapsed.TotalSeconds;
  if(frameTime>=Duration) { Finish();return; }
  // The last plane is pure white, so reducing its opacity reveals the real app.
  double opacity=Math.Max(.01,VeilOpacity(frameTime));
  if(Math.Abs(Opacity-opacity)>.0001)Opacity=opacity;
  Invalidate();
 }
 internal void Finish() {
  if(finished)return;finished=true;timer.Stop();StopSound();
  if(!application.IsDisposed)application.Opacity=1;
  Close();
 }
 void StopSound() {
  if(sound!=null){try{sound.Stop();}catch{}sound.Dispose();sound=null;}
  if(soundStream!=null){soundStream.Dispose();soundStream=null;}
 }
 protected override bool ProcessCmdKey(ref Message message,Keys keys) {
  if(keys==Keys.Escape || keys==Keys.Space || keys==Keys.Enter){Finish();return true;}
  return base.ProcessCmdKey(ref message,keys);
 }
 protected override void OnFormClosing(FormClosingEventArgs e) {
  // Closing the app with Alt+F4 still closes the app, rather than only its intro.
  bool closeApplication=!finished && e.CloseReason==CloseReason.UserClosing;
  finished=true;timer.Stop();StopSound();
  base.OnFormClosing(e);
  if(closeApplication && !application.IsDisposed)application.BeginInvoke(new Action(()=>application.Close()));
 }
 protected override void Dispose(bool disposing) {
  if(disposing){application.LocationChanged-=FollowOwner;application.SizeChanged-=FollowOwner;timer.Dispose();StopSound();logo.Dispose();backgroundGold.Dispose();}
  base.Dispose(disposing);
 }

 protected override void OnPaint(PaintEventArgs e) {
  DrawFrame(e.Graphics,ClientSize,frameTime);
 }

 internal void DrawFrame(Graphics graphics,Size size,double seconds) {
  if(size.Width<1||size.Height<1)return;
  graphics.Clear(Color.FromArgb(4,19,41));
  if(seconds>=VeilOpen){graphics.Clear(Color.White);return;}
  var state=graphics.Save();
  try {
   graphics.SmoothingMode=SmoothingMode.AntiAlias;
   graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
   graphics.CompositingQuality=CompositingQuality.HighQuality;
   graphics.ScaleTransform(size.Width/1100f,size.Height/740f);
   if(background!=null)graphics.DrawImage(background,new Rectangle(0,0,1100,740));
   using(var shade=new LinearGradientBrush(new Rectangle(0,0,1100,740),Color.FromArgb(215,2,14,34),Color.FromArgb(140,2,20,44),90f))graphics.FillRectangle(shade,0,0,1100,740);
   DrawBackgroundGlow(graphics,seconds);
   DrawLogo(graphics,seconds);
   DrawParticles(graphics,seconds);
   int veil=(int)(255*Ease((seconds-VeilStart)/(VeilOpen-VeilStart)));
   if(veil>0)using(var white=new SolidBrush(Color.FromArgb(veil,255,255,255)))graphics.FillRectangle(white,0,0,1100,740);
  } finally {graphics.Restore(state);}
 }

 static Bitmap CreateBackgroundGlow(Image source,out byte[] alpha,out byte[] pixels) {
  var glow=new Bitmap(GlowWidth,GlowHeight,PixelFormat.Format32bppArgb);
  alpha=new byte[GlowWidth*GlowHeight];pixels=new byte[GlowWidth*GlowHeight*4];
  if(source==null)return glow;
  using(var graphics=Graphics.FromImage(glow)) {
   graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
   graphics.DrawImage(source,new Rectangle(0,0,GlowWidth,GlowHeight));
  }
  var bounds=new Rectangle(0,0,GlowWidth,GlowHeight);
  var data=glow.LockBits(bounds,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
  try {
   Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
   var signal=new float[alpha.Length];var horizontal=new float[alpha.Length];
   var histogram=new int[256];
   for(int y=0;y<GlowHeight;y++) {
    Array.Clear(histogram,0,histogram.Length);
    int row=y*GlowWidth;
    for(int x=0;x<GlowWidth;x++)histogram[pixels[(row+x)*4]]++;
    int median=0,total=0;
    for(;median<255;median++){total+=histogram[median];if(total>=GlowWidth/2)break;}
    for(int x=0;x<GlowWidth;x++) {
     int offset=(row+x)*4;
     // Follow both the cyan filaments and the broad blue glow of the original
     // bands. A row median separates that glow from the flat blue background.
     float cyan=4*pixels[offset+1]-2*pixels[offset]-pixels[offset+2]+28;
     float blue=(pixels[offset]-median-5)*1.15f;
     signal[row+x]=Math.Max(cyan,blue);
    }
   }
   // A small binomial blur removes JPEG grain without moving the original bands.
   for(int y=0;y<GlowHeight;y++)for(int x=0;x<GlowWidth;x++) {
    int row=y*GlowWidth;
    horizontal[row+x]=(signal[row+Math.Max(0,x-2)]+4*signal[row+Math.Max(0,x-1)]+6*signal[row+x]+4*signal[row+Math.Min(GlowWidth-1,x+1)]+signal[row+Math.Min(GlowWidth-1,x+2)])/16;
   }
   for(int y=0;y<GlowHeight;y++)for(int x=0;x<GlowWidth;x++) {
    int i=y*GlowWidth+x,offset=i*4;
    double value=(horizontal[Math.Max(0,y-2)*GlowWidth+x]+4*horizontal[Math.Max(0,y-1)*GlowWidth+x]+6*horizontal[i]+4*horizontal[Math.Min(GlowHeight-1,y+1)*GlowWidth+x]+horizontal[Math.Min(GlowHeight-1,y+2)*GlowWidth+x])/16;
    double strength=Math.Pow(Clamp(value/34),.65);
    if(strength<.035)strength=0;
    // Keep the quiet central field blue. Its broad vertical gradient is not a
    // ribbon; feather its boundary towards the original two V-shaped fans.
    double centralGap=GlowWidth*.26*(1-y/(double)GlowHeight);
    double fan=Ease((Math.Abs(x-GlowWidth*.5)-centralGap)/35);
    alpha[i]=(byte)(240*strength*fan);
    pixels[offset]=(byte)(36+80*strength);
    pixels[offset+1]=(byte)(185+50*strength);
    pixels[offset+2]=255;pixels[offset+3]=alpha[i];
   }
   Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
  } finally {glow.UnlockBits(data);}
  return glow;
 }

 void DrawBackgroundGlow(Graphics graphics,double seconds) {
  double rise=Ease((seconds-.20)/2.50), fade=1-Ease((seconds-4.25)/1.0);
  if(rise<=0 || fade<=0)return;
  double front=820-980*rise;
  // Feather the advancing light across the stationary, texture-matched bands.
  // Only alpha changes; neither the background nor its V lines move or separate.
  for(int y=0;y<GlowHeight;y++) {
   double intensity=Ease((y-front)/105)*fade;
   int row=y*GlowWidth;
   for(int x=0;x<GlowWidth;x++)backgroundGoldPixels[(row+x)*4+3]=(byte)(backgroundGoldAlpha[row+x]*intensity);
  }
  var data=backgroundGold.LockBits(new Rectangle(0,0,GlowWidth,GlowHeight),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
  try {Marshal.Copy(backgroundGoldPixels,0,data.Scan0,backgroundGoldPixels.Length);}
  finally {backgroundGold.UnlockBits(data);}
  graphics.DrawImage(backgroundGold,new Rectangle(0,0,GlowWidth,GlowHeight));
 }

 static void LogoPose(double seconds,out float y,out float scale,out double yaw) {
  double entry=Ease((seconds-1.45)/1.05);
  double bounce=Math.Max(0,seconds-2.45);
  double hop=Math.Abs(Math.Sin(bounce*4.0))*Math.Exp(-bounce*.85);
  y=(float)(610-290*entry-46*hop);
  double pop=Math.Sin(Clamp((seconds-2.0)/3.0)*Math.PI)*.23;
  scale=(float)((.32+.68*entry)*(1+pop));
  double turn=Clamp((seconds-1.65)/3.35);
  yaw=4*Math.PI*(1-Math.Pow(1-turn,2));
 }
 void DrawLogo(Graphics graphics,double seconds) {
  float y,scale;double yaw;LogoPose(seconds,out y,out scale,out yaw);
  float opacity=(float)Ease((seconds-1.45)/.55);if(opacity<=0)return;
  float diameter=270*scale, half=diameter/2;
  double cosine=Math.Cos(yaw);
  if(Math.Abs(cosine)<.045)cosine=cosine<0?-.045:.045;
  float horizontal=half*(float)cosine;
  float tilt=(float)Math.Sin(yaw)*half*.10f;
  using(var halo=new GraphicsPath()) {
   halo.AddEllipse(550-half-45,y-half-45,diameter+90,diameter+90);
   using(var glow=new PathGradientBrush(halo)) {
    glow.CenterColor=Color.FromArgb((int)(opacity*65),140,211,255);
    glow.SurroundColors=new[]{Color.FromArgb(0,140,211,255)};
    graphics.FillPath(glow,halo);
   }
  }
  using(var attributes=new ImageAttributes()) {
   var matrix=new ColorMatrix();matrix.Matrix33=opacity;attributes.SetColorMatrix(matrix);
   graphics.DrawImage(logo,new[]{new PointF(550-horizontal,y-half+tilt),new PointF(550+horizontal,y-half-tilt),new PointF(550-horizontal,y+half+tilt)},new RectangleF(0,0,logo.Width,logo.Height),GraphicsUnit.Pixel,attributes);
  }
  using(var brush=new SolidBrush(Color.FromArgb((int)(opacity*230),226,239,250)))
  using(var font=new Font("Segoe UI Light",23,FontStyle.Regular))
  using(var format=new StringFormat {Alignment=StringAlignment.Center})
   graphics.DrawString("XCIPTV-PC",font,brush,new RectangleF(250,561,600,44),format);
 }

 static double Noise(int value) { double n=Math.Sin(value*127.1+311.7)*43758.5453;return n-Math.Floor(n); }
 static void DrawParticles(Graphics graphics,double seconds) {
  for(int i=0;i<140;i++) {
   double birth=1.7+i*.025,age=seconds-birth,life=.7+Noise(i+3)*.9;
   if(age<0 || age>life || birth>5.15)continue;
   float originY,scale;double yaw;LogoPose(birth,out originY,out scale,out yaw);
   float x=550+(float)((Noise(i+7)-.5)*62*scale+(Noise(i+11)-.5)*190*age);
   float y=originY+132*scale+(float)(age*(65+Noise(i+19)*85)+age*age*35);
   int alpha=(int)(230*Math.Sin(Math.PI*age/life)*(.6+.4*Math.Abs(Math.Sin(age*14+i))));
   float radius=(float)(1.2+Noise(i+23)*3.8);
   using(var brush=new SolidBrush(Color.FromArgb(Math.Max(0,alpha),223,233,245))) {
    if(i%3!=0){graphics.FillEllipse(brush,x-radius/2,y-radius/2,radius,radius);continue;}
    var points=new PointF[10];
    for(int k=0;k<10;k++){double angle=k*Math.PI/5-Math.PI/2+age;float r=k%2==0?radius:radius*.35f;points[k]=new PointF(x+(float)Math.Cos(angle)*r,y+(float)Math.Sin(angle)*r);}
    graphics.FillPolygon(brush,points);
   }
  }
 }
}

public partial class XCIPTVPC {
 TaskCompletionSource<bool> startupFinished;
 Task WaitForStartupIntro() { return startupFinished==null ? Task.FromResult(true) : startupFinished.Task; }
 void PrepareStartupIntro() {
  startupFinished=new TaskCompletionSource<bool>();Opacity=0;
  Shown+=(s,e)=>{
   try {
    var intro=new StartupIntro(this,logoImage,BackgroundImage);
    intro.FormClosed+=(sender,args)=>{if(!IsDisposed)Opacity=1;startupFinished.TrySetResult(true);intro.Dispose();};
    intro.Show(this);
   } catch {Opacity=1;startupFinished.TrySetResult(true);}
  };
 }

 static void StartupIntroTest() {
  using(var window=new XCIPTVPC()) {
   window.Show();window.Activate();
   using(var intro=new StartupIntro(window,window.logoImage,window.BackgroundImage)) {
    string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ui-previews");Directory.CreateDirectory(folder);
    foreach(double time in new[]{.8,1.25,2.7,3.6,4.8,5.6}) {
     using(var bitmap=new Bitmap(1100,740)) {
      using(var graphics=Graphics.FromImage(bitmap))intro.DrawFrame(graphics,bitmap.Size,time);
      bitmap.Save(Path.Combine(folder,"intro-"+time.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+".png"));
      if(time==1.25) {
       int gold=0;
       for(int y=80;y<720;y+=3)for(int x=50;x<1050;x+=3){Color p=bitmap.GetPixel(x,y);if(p.R>170 && p.G>100 && p.B<140)gold++;}
       if(gold<30)throw new Exception("Golden illumination on the original background bands did not render");
      }
     }
    }
    if(StartupIntro.VeilOpacity(5.72)!=1 || StartupIntro.VeilOpacity(6.3)<=0 || StartupIntro.VeilOpacity(6.3)>=1 || StartupIntro.VeilOpacity(6.9)!=0)
     throw new Exception("White veil timing invalid");
    intro.Show(window);
    EpisodeWait(()=>intro.IsDisposed || !intro.Visible,9500,"Startup animation did not finish");
    if(window.Opacity!=1 || !window.Visible || window.WindowState==FormWindowState.Minimized)
     throw new Exception("Startup did not reveal the existing application");
   }
   using(var skipped=new StartupIntro(window,window.logoImage,window.BackgroundImage)) {
    skipped.Show(window);WaitUi(100);skipped.Finish();
    if(skipped.Visible || window.Opacity!=1)throw new Exception("Skip startup did not restore application");
   }
   // Verify that login/updater continuations are released after the opening.
   if(!window.WaitForStartupIntro().IsCompleted)throw new Exception("Startup gate without intro is pending");
   window.Close();
  }
  using(var prepared=new XCIPTVPC()) {
   prepared.PrepareStartupIntro();
   if(prepared.WaitForStartupIntro().IsCompleted)throw new Exception("Startup did not defer login/update work");
   prepared.Show();prepared.Activate();WaitUi(150);
   foreach(Form owned in prepared.OwnedForms) {
    var opening=owned as StartupIntro;if(opening!=null)opening.Finish();
   }
   EpisodeWait(()=>prepared.WaitForStartupIntro().IsCompleted,2000,"Skipping intro did not release login/update work");
   if(prepared.Opacity!=1)throw new Exception("Prepared startup left application transparent");
   prepared.Close();
  }
 }
}
