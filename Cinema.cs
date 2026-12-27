using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

public sealed class MediaDetails {
 public string Plot="Sinopse não informada pelo provedor.",Rating="Não informada",Genre="Não informado",Date="Não informada",Cast="",Director="",Backdrop="",Cover="";public object Episodes;
 public string Summary{get{return "CLASSIFICAÇÃO: "+Rating+"   GÊNERO: "+Genre+"   DATA: "+Date;}}
}
public class FloatingPanel : Form {
 public FloatingPanel(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;BackColor=Color.FromArgb(9,16,23);ForeColor=Color.FromArgb(210,239,247);Opacity=.94;}
 internal Func<int, bool> MediaCommand;
 protected override void WndProc(ref Message message) {
  if (message.Msg == 0x0319 && MediaCommand != null && MediaCommand((int)((message.LParam.ToInt64() >> 16) & 0xfff))) {
   message.Result = new IntPtr(1);
   return;
  }
  base.WndProc(ref message);
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000;return p;}}
}
public class GlyphButton : Button {
 public string Glyph;public bool Marked;
 public GlyphButton(string glyph,string name){Glyph=glyph;AccessibleName=name;Text="";Size=new Size(66,54);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Color.FromArgb(9,16,23);ForeColor=Color.FromArgb(202,234,243);Cursor=Cursors.Hand;}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;var saved=g.Save();g.TranslateTransform(Width/2f,Height/2f);float scale=Math.Min(1f,(Width-4)/48f);g.ScaleTransform(scale,scale);g.TranslateTransform(-24,-24);using(var p=new Pen(Enabled?ForeColor:Color.DimGray,3))using(var b=new SolidBrush(Enabled?ForeColor:Color.DimGray)){
 if(Glyph=="play")g.FillPolygon(b,new[]{new Point(12,5),new Point(12,43),new Point(40,24)});
 else if(Glyph=="pause"){g.FillRectangle(b,10,6,10,36);g.FillRectangle(b,29,6,10,36);}
 else if(Glyph=="rew"||Glyph=="fwd"){bool back=Glyph=="rew";for(int i=0;i<2;i++){int x=2+i*23;g.FillPolygon(b,back?new[]{new Point(x+21,7),new Point(x+21,41),new Point(x,24)}:new[]{new Point(x,7),new Point(x,41),new Point(x+21,24)});}}
 else if(Glyph=="aspect"){g.DrawRectangle(p,3,5,42,35);g.DrawLine(p,3,16,45,16);g.DrawLine(p,17,16,17,40);g.DrawLine(p,31,16,31,40);}
 else if(Glyph=="cc"){g.DrawRectangle(p,2,6,44,35);using(var f=new Font("Segoe UI",19,FontStyle.Bold))g.DrawString("CC",f,b,0,6);}
 else if(Glyph=="settings"){g.DrawRectangle(p,2,6,34,27);g.DrawPolygon(p,new[]{new Point(12,12),new Point(12,27),new Point(23,20)});g.DrawEllipse(p,25,24,20,20);for(int i=0;i<8;i++){double a=i*Math.PI/4;g.DrawLine(p,(float)(35+10*Math.Cos(a)),(float)(34+10*Math.Sin(a)),(float)(35+15*Math.Cos(a)),(float)(34+15*Math.Sin(a)));}}
 else if(Glyph=="speaker"){g.FillRectangle(b,5,17,10,15);g.FillPolygon(b,new[]{new Point(13,17),new Point(26,7),new Point(26,41),new Point(13,32)});g.DrawArc(p,23,12,15,24,-65,130);g.DrawArc(p,23,5,23,38,-65,130);}
 else if(Glyph=="music"){g.DrawLine(p,28,4,28,33);g.DrawLine(p,28,5,43,5);g.DrawLine(p,28,11,40,11);g.FillEllipse(b,8,27,21,16);if(Marked){using(var red=new Pen(Color.OrangeRed,4))g.DrawLine(red,4,44,44,3);}}
 else if(Glyph=="record"){g.DrawRectangle(p,5,4,37,39);g.DrawRectangle(p,13,4,21,13);g.FillEllipse(Marked?Brushes.OrangeRed:b,16,25,15,15);}
 else if(Glyph=="monitor"){g.DrawRectangle(p,3,8,25,23);g.DrawRectangle(p,17,16,26,23);g.DrawLine(p,26,43,35,43);}
 else if(Glyph=="fullscreen"||Glyph=="window"){for(int x=0;x<2;x++)for(int y=0;y<2;y++){int px=x==0?6:42,py=y==0?6:42;int dx=x==0?11:-11,dy=y==0?11:-11;if(Glyph=="window"){px+=dx;py+=dy;dx=-dx;dy=-dy;}g.DrawLines(p,new[]{new Point(px+dx,py),new Point(px,py),new Point(px,py+dy)});}}
 else if(Glyph=="back"){g.DrawLines(p,new[]{new Point(24,6),new Point(6,24),new Point(24,42)});g.DrawLine(p,7,24,43,24);}
 else {g.DrawRectangle(p,5,6,38,34);g.DrawLine(p,13,6,13,14);g.DrawLine(p,35,32,35,40);}
 }g.Restore(saved);}
}
public class TimelineBar : Control {
 int position;public int Minimum{get;set;}public int Maximum{get;set;}public TickStyle TickStyle{get;set;}
 public int Value{get{return position;}set{position=Math.Max(Minimum,Math.Min(Maximum,value));Invalidate();}}
 public TimelineBar(){Maximum=1000;Height=32;DoubleBuffered=true;SetStyle(ControlStyles.Selectable,true);TabStop=true;Cursor=Cursors.Hand;AccessibleName="Posição do vídeo";}
 void SeekAt(int x){if(Enabled)Value=Minimum+(int)((double)Math.Max(0,Math.Min(Width-16,x-8))/Math.Max(1,Width-16)*(Maximum-Minimum));}
 protected override void OnMouseDown(MouseEventArgs e){Focus();Capture=true;SeekAt(e.X);base.OnMouseDown(e);}
 protected override void OnMouseMove(MouseEventArgs e){if(Capture)SeekAt(e.X);base.OnMouseMove(e);}
 protected override void OnMouseUp(MouseEventArgs e){SeekAt(e.X);Capture=false;base.OnMouseUp(e);}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;int y=Height/2;using(var pen=new Pen(Color.FromArgb(110,127,137),5))g.DrawLine(pen,8,y,Math.Max(8,Width-8),y);int x=8+(int)((Width-16)*(position-Minimum)/(double)Math.Max(1,Maximum-Minimum));using(var pen=new Pen(Color.FromArgb(60,198,232),5))g.DrawLine(pen,8,y,x,y);using(var brush=new SolidBrush(Enabled?Color.FromArgb(60,198,232):Color.LightGray))g.FillEllipse(brush,x-5,y-5,10,10);}
}
public partial class XCIPTVPC {
 Panel detailsScreen;PictureBox detailsCover;Label detailsName,detailsRating,detailsDate,detailsGenre,detailsCast,detailsPlot,detailsDirector;FlowLayoutPanel detailsActions;Button detailsPlay,detailsBack;
 FloatingPanel overlay,playerBack;PictureBox playingCover;Label playingMetadata,endTime;GlyphButton jumpBack,jumpForward,aspectButton,subtitleButton,settingsButton,muteButton,recordButton,fullscreenButton,monitorButton;ToolTip buttonHints=new ToolTip();
 DateTime videoInputReadyAt;ListWheelRouter wheelRouter;bool videoMouseDown;Point videoPressPoint;System.Windows.Forms.Timer cinemaTimer;DateTime lastActivity=DateTime.UtcNow;Point lastPointer;bool chromeHidden,muted,recordDialog,closingCinema;int aspectMode,detailsEpoch;Entry detailEntry,currentMedia;string currentUrl,recordPath;EmbeddedVlc recorder;DateTime recordStarted;
 ToolTip scrollHint=new ToolTip(){AutoPopDelay=30000,InitialDelay=1500,ReshowDelay=500};Control hoverList;DateTime hoverSince;bool hintShown;DateTime hintUntil,lastHintUpdate;Point hintPointer;
 bool borderlessPlayerWindow;
 bool Immersive{get{return cinemaFullscreen||WindowState==FormWindowState.Maximized;}}
 void BuildCinema(){KeyPreview=true;InitializeNavigation();
  Shown += (sender,args) => InstallPlayerRemoteHook();
  detailsScreen=new BufferedPage(){Dock=DockStyle.Fill,Visible=false,BackgroundImageLayout=ImageLayout.Stretch,BackColor=Color.FromArgb(13,25,34)};Controls.Add(detailsScreen);
  detailsCover=new PictureBox(){SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent};detailsScreen.Controls.Add(detailsCover);
  detailsName=DetailLabel(28,Color.White);detailsRating=DetailLabel(16,Color.Gold);detailsDate=DetailLabel(13,Color.LightBlue);detailsGenre=DetailLabel(14,Color.White);detailsCast=DetailLabel(12,Color.YellowGreen);detailsPlot=DetailLabel(14,Color.White);detailsDirector=DetailLabel(13,Color.LightSteelBlue);
  detailsActions=new FlowLayoutPanel(){Dock=DockStyle.Bottom,Height=110,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(20,0,20,5),BackColor=Color.FromArgb(14,22,29)};
  detailsPlay=PlayerButton("REPRODUZIR",500);detailsPlay.Height=45;detailsPlay.Font=new Font("Segoe UI",15);detailsPlay.Click+=async(s,e)=>{if(detailEntry==null||busy)return;if(kind=="series"&&!episodes){var series=detailEntry;await LoadEpisodes(series);ShowBrowser();}else await StartMedia(detailEntry);};
  detailsBack=PlayerButton("VOLTAR À LISTA ANTERIOR",500);detailsBack.Height=40;detailsBack.Click+=(s,e)=>ShowBrowser();detailsActions.Controls.Add(detailsPlay);detailsActions.Controls.Add(detailsBack);detailsScreen.Controls.Add(detailsActions);detailsScreen.Resize+=(s,e)=>LayoutDetails();
  AddScrollHint(items);AddScrollHint(categorySide);wheelRouter=new ListWheelRouter((QuietListBox)categorySide,items);
  cinemaTimer=new System.Windows.Forms.Timer(){Interval=32};cinemaTimer.Tick+=(s,e)=>{CheckPointer();RefreshOverlays();};cinemaTimer.Start();LocationChanged+=(s,e)=>RefreshOverlays();Resize+=(s,e)=>RefreshOverlays();
 }
 Label DetailLabel(float size,Color color){var label=new Label(){Font=new Font("Segoe UI",size),ForeColor=color,BackColor=Color.Transparent,AutoEllipsis=true};detailsScreen.Controls.Add(label);return label;}
 void LayoutDetails(){if(detailsScreen==null)return;int w=detailsScreen.ClientSize.Width,h=detailsScreen.ClientSize.Height;int cover=Math.Max(170,Math.Min(300,w/5));int x=cover+50,r=w-x-30;detailsCover.SetBounds(20,100,cover,Math.Min(440,h-225));detailsName.SetBounds(x,95,r,80);detailsRating.SetBounds(x,175,r,32);detailsDate.SetBounds(x,210,r,27);detailsGenre.SetBounds(x,240,r,30);detailsCast.SetBounds(x,274,r,42);detailsPlot.SetBounds(x,325,r,Math.Max(70,h-490));detailsDirector.SetBounds(x,h-160,r,35);detailsPlay.Width=detailsBack.Width=Math.Max(200,w-52);}
 static string First(Dictionary<string,object> d,params string[] keys){foreach(var key in keys){string value=Get(d,key);if(!string.IsNullOrWhiteSpace(value)&&value!="null")return value;}return "";}
 static MediaDetails ParseDetails(Dictionary<string,object> info,Entry entry){var m=new MediaDetails();string v=First(info,"plot","description");if(v!="")m.Plot=v;v=First(info,"rating","rating_5based");if(v!="")m.Rating=v;v=First(info,"genre");if(v!="")m.Genre=v;v=First(info,"releasedate","releaseDate","release_date","year");if(v!="")m.Date=v;m.Cast=First(info,"cast","actors");m.Director=First(info,"director");m.Cover=First(info,"movie_image","cover","stream_icon");if(m.Cover=="")m.Cover=entry.Icon;object raw;if(info.TryGetValue("backdrop_path",out raw)){var urls=Rows(raw).Select(Convert.ToString).ToArray();m.Backdrop=urls.Length>0?urls[0]:raw as string??"";}return m;}
 async Task ShowDetails(Entry entry){
  if(busy)return;int epoch=++detailsEpoch;detailEntry=entry;detailsPlay.Enabled=false;detailsName.Text=entry.Name;detailsRating.Text="Carregando informações…";detailsDate.Text=detailsGenre.Text=detailsCast.Text=detailsPlot.Text=detailsDirector.Text="";detailsCover.Image=logoImage;var old=detailsScreen.BackgroundImage;detailsScreen.BackgroundImage=null;if(old!=null)old.Dispose();LayoutDetails();ChangePage(detailsScreen,()=>AttachHome(detailsScreen));
  try{if(entry.Details==null){if(host!=null){var response=Dict(await Fetch(Api((kind=="series"&&!episodes?"get_series_info&series_id=":"get_vod_info&vod_id=")+Esc(entry.Id))));object raw;var info=response.TryGetValue("info",out raw)?Dict(raw):new Dictionary<string,object>();entry.Details=ParseDetails(info,entry);if(response.TryGetValue("episodes",out raw))entry.Details.Episodes=raw;}else entry.Details=new MediaDetails(){Cover=entry.Icon};}}catch{entry.Details=new MediaDetails(){Cover=entry.Icon};}
  if(epoch!=detailsEpoch||detailEntry!=entry||!detailsScreen.Visible)return;RenderDetails(entry);detailsPlay.Enabled=true;
  var metadata=entry.Details;var images=await Task.WhenAll(LoadArtwork(metadata.Cover,false),LoadArtwork(metadata.Backdrop,true));if(epoch!=detailsEpoch||!detailsScreen.Visible){foreach(var image in images)if(image!=null)image.Dispose();return;}FreezeWindow(true);try{ReplaceCover(detailsCover,images[0]??logoImage);detailsScreen.BackgroundImage=images[1];}finally{FreezeWindow(false);}
 }
 void RenderDetails(Entry entry){var m=entry.Details??new MediaDetails();detailsName.Text=entry.Name;detailsRating.Text="★ "+m.Rating;detailsDate.Text=m.Date;detailsGenre.Text=m.Genre;detailsCast.Text=m.Cast;detailsPlot.Text=m.Plot;detailsDirector.Text=m.Director==""?"":"Direção: "+m.Director;detailsPlay.Text=kind=="series"&&!episodes?"ESCOLHER EPISÓDIO":"REPRODUZIR";LayoutDetails();}
 static async Task<Image> LoadArtwork(string url,bool dim){Uri uri;if(!Uri.TryCreate(url,UriKind.Absolute,out uri)||(uri.Scheme!="https"&&uri.Scheme!="http"))return null;return await Task.Run(()=>{try{var request=(HttpWebRequest)WebRequest.Create(uri);request.Timeout=6000;request.ReadWriteTimeout=6000;using(var response=request.GetResponse())using(var stream=response.GetResponseStream())using(var bytes=new MemoryStream()){var buffer=new byte[8192];int count;while((count=stream.Read(buffer,0,buffer.Length))>0){if(bytes.Length+count>6*1024*1024)return null;bytes.Write(buffer,0,count);}bytes.Position=0;using(var input=Image.FromStream(bytes)){if(input.Width>8192||input.Height>8192)return null;var result=new Bitmap(dim?1600:400,dim?900:600);using(var g=Graphics.FromImage(result)){g.Clear(Color.FromArgb(13,25,34));float scale=dim?Math.Max(1600f/input.Width,900f/input.Height):Math.Min(400f/input.Width,600f/input.Height);int w=(int)(input.Width*scale),h=(int)(input.Height*scale);g.DrawImage(input,(result.Width-w)/2,(result.Height-h)/2,w,h);if(dim)using(var shade=new SolidBrush(Color.FromArgb(165,0,0,0)))g.FillRectangle(shade,0,0,result.Width,result.Height);}return (Image)result;}}}catch{return null;}});}
 void ReplaceCover(PictureBox picture,Image image){var old=picture.Image;picture.Image=image;if(old!=null&&old!=logoImage&&old!=image)old.Dispose();}
 void AddScrollHint(Control control){control.MouseEnter+=(s,e)=>{hoverList=control;hoverSince=DateTime.UtcNow;hintShown=false;lastHintUpdate=DateTime.MinValue;};control.MouseLeave+=(s,e)=>{scrollHint.Hide(control);if(hoverList==control)hoverList=null;};}
 bool ApplicationForeground(){return NativePointer.OwnProcessForeground();}
 bool VideoHit(Point screen){if(videoSurface==null||!videoSurface.Visible||!videoSurface.RectangleToScreen(videoSurface.ClientRectangle).Contains(screen))return false;IntPtr hit=NativePointer.WindowAt(screen);return hit==videoSurface.Handle||NativePointer.Child(videoSurface.Handle,hit);}
 bool playerCursorHidden, revealOnVideoRelease;
 void SetPlayerCursorHidden(bool hide) {
  if (hide == playerCursorHidden) return;
  playerCursorHidden = hide;
  if (hide) Cursor.Hide(); else Cursor.Show();
 }

 void ProcessVideoPointer(Point point, bool down, bool pressedSincePoll, bool hit) {
  if (down) {
   if (!videoMouseDown && hit) {
    videoMouseDown = true;
    videoPressPoint = point;
    revealOnVideoRelease = !overlay.Visible;
    lastActivity = DateTime.UtcNow;
   }
   return;
  }
  bool wasDown = videoMouseDown;
  bool click = wasDown && hit && Math.Abs(point.X-videoPressPoint.X)<8 && Math.Abs(point.Y-videoPressPoint.Y)<8;
  bool reveal = wasDown ? revealOnVideoRelease : !overlay.Visible;
  videoMouseDown = false;
  if (!click && (wasDown || !pressedSincePoll || !hit)) return;
  lastActivity = DateTime.UtcNow;
  SetPlayerCursorHidden(false);
  if (!reveal) TogglePause();
  RefreshOverlays();
 }

 void TogglePause() {
  lastActivity = DateTime.UtcNow;
  if (engine == null) return;
  bool paused = engine.State != 4;
  if (!paused && kind == "live" && !string.IsNullOrEmpty(currentUrl)) {
   try { engine.Play(currentUrl); }
   catch (Exception) { MessageBox.Show(this, "Não foi possível retomar o canal ao vivo.", "XCIPTV-PC"); }
  } else {
   engine.Pause(paused);
  }
  if (recorder != null) recorder.Pause(paused);
 }
 void CheckPointer(){var pointer=Cursor.Position;if(pointer!=lastPointer){lastPointer=pointer;SetPlayerCursorHidden(false);if(!PointerOverEpisodePrompt(pointer)){lastActivity=DateTime.UtcNow;chromeHidden=false;}}if((playbackScreen!=null&&playbackScreen.Visible)&&ApplicationForeground()){short state=NativePointer.ButtonState();if(DateTime.UtcNow>=videoInputReadyAt)ProcessVideoPointer(pointer,(state&0x8000)!=0,(state&1)!=0,VideoHit(pointer));else videoMouseDown=false;}else videoMouseDown=false;if(hoverList!=null&&hoverList.Visible){var elapsed=DateTime.UtcNow-hoverSince;if(!hintShown&&elapsed.TotalSeconds>=2){hintShown=true;hintUntil=DateTime.UtcNow.AddSeconds(30);}if(hintShown&&DateTime.UtcNow<hintUntil){if((lastHintUpdate==DateTime.MinValue||pointer!=hintPointer)&&(DateTime.UtcNow-lastHintUpdate).TotalMilliseconds>=120){var local=hoverList.PointToClient(pointer);scrollHint.Show("use a rolagem do mouse para descer e subir na listagem",hoverList,Math.Max(0,local.X+16),Math.Max(0,local.Y+22),Math.Max(1,(int)(hintUntil-DateTime.UtcNow).TotalMilliseconds));lastHintUpdate=DateTime.UtcNow;hintPointer=pointer;}}else if(hintShown)scrollHint.Hide(hoverList);}}
 void BuildPlayer(TableLayoutPanel root){
  videoSplit=new SplitContainer(){Dock=DockStyle.Fill,Size=new Size(960,420),SplitterDistance=280,Panel1MinSize=160,Panel2MinSize=320,BackColor=Color.FromArgb(8,38,79)};videoSplit.Panel1.Controls.Add(items);root.Controls.Add(videoSplit);
  playerPane=new Panel(){Dock=DockStyle.Fill,BackColor=Color.Black};videoSplit.Panel2.Controls.Add(playerPane);videoSurface=new Panel(){Dock=DockStyle.Fill,BackColor=Color.Black};videoSurface.HandleCreated+=(s,e)=>{if(engine!=null)engine.SetWindow(videoSurface.Handle);};playerPane.Controls.Add(videoSurface);
  mediaTitle=new Label();overlay=new FloatingPanel();overlay.MediaCommand=ForwardPlayerMediaCommand;var layout=new TableLayoutPanel(){Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(10)};layout.RowStyles.Add(new RowStyle(SizeType.Absolute,34));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,66));overlay.Controls.Add(layout);
  var progress=new TableLayoutPanel(){Dock=DockStyle.Fill,ColumnCount=3};progress.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,82));progress.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));progress.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,95));layout.Controls.Add(progress);
  playbackTime=new Label(){Font=new Font("Segoe UI",11),Text="00:00:00",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.LightCyan};progress.Controls.Add(playbackTime);
  seek=new TimelineBar(){Dock=DockStyle.Fill,Minimum=0,Maximum=1000,TickStyle=TickStyle.None,Enabled=false,Margin=Padding.Empty};seek.MouseDown+=(s,e)=>seeking=true;seek.MouseUp+=(s,e)=>{if(engine!=null&&engine.Seekable&&recorder==null)engine.Position=seek.Value/1000f;seeking=false;};progress.Controls.Add(seek);
  endTime=new Label(){Font=new Font("Segoe UI",11),Text="Ao vivo",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight,ForeColor=Color.LightCyan};progress.Controls.Add(endTime);
  var metadata=new Panel(){Dock=DockStyle.Fill};playingCover=new PictureBox(){Dock=DockStyle.Left,Width=72,SizeMode=PictureBoxSizeMode.Zoom,Image=logoImage};metadata.Controls.Add(playingCover);playingMetadata=new Label(){Dock=DockStyle.Fill,Padding=new Padding(14,5,3,3),Font=new Font("Segoe UI",13),ForeColor=Color.White};metadata.Controls.Add(playingMetadata);playingMetadata.BringToFront();layout.Controls.Add(metadata);BuildEpisodeControls();
  var controls=new FlowLayoutPanel(){Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,AutoScroll=false};layout.Controls.Add(controls);
  recordButton=MakeGlyph("record","Gravar trecho / terminar gravação",()=>ToggleRecording());muteButton=MakeGlyph("music","Silenciar / ativar áudio",()=>{muted=!muted;if(engine!=null)engine.Mute(muted);muteButton.Marked=muted;muteButton.Invalidate();});settingsButton=MakeGlyph("settings","Configurações do player",()=>ShowPlayerSettings());subtitleButton=MakeGlyph("cc","Legendas disponíveis",()=>ShowSubtitles());aspectButton=MakeGlyph("aspect","Proporção / zoom",()=>CycleAspect());jumpForward=MakeGlyph("fwd","Avançar 1 minuto",()=>Jump(60000));pauseButton=MakeGlyph("pause","Reproduzir / pausar",()=>{TogglePause();});jumpBack=MakeGlyph("rew","Voltar 1 minuto",()=>Jump(-60000));
  fullscreenButton=MakeGlyph("fullscreen","Tela cheia / modo janela (F11)",ToggleFullscreen);
  monitorButton=MakeGlyph("monitor","Mover para outro monitor",MovePlayerToNextMonitor);
  controls.Controls.AddRange(new Control[]{fullscreenButton,monitorButton,recordButton,muteButton,settingsButton,subtitleButton,aspectButton,jumpForward,pauseButton,jumpBack});var volumePanel=new FlowLayoutPanel(){Width=160,Height=54,WrapContents=false,Margin=new Padding(3)};var speaker=MakeGlyph("speaker","Regular volume",()=>volume.Focus());speaker.Width=40;speaker.Height=46;speaker.Margin=Padding.Empty;volumePanel.Controls.Add(speaker);volume=new TrackBar(){Minimum=0,Maximum=100,Value=80,Width=110,Height=45,TickStyle=TickStyle.None,Margin=new Padding(0,9,0,0),AccessibleName="Regular volume"};volumePanel.Controls.Add(volume);controls.Controls.Add(volumePanel);volume.ValueChanged+=(s,e)=>{if(engine!=null)engine.Volume(volume.Value);};
  playerBack=new FloatingPanel(){Size=new Size(150,60),MediaCommand=ForwardPlayerMediaCommand};var goBack=MakeGlyph("back","Voltar à sinopse ou à lista",()=>ReturnFromPlayer());goBack.Dock=DockStyle.Left;var goHome=new HomeButton(){Dock=DockStyle.Right};goHome.Click+=(s,e)=>ShowHome();playerBack.Controls.Add(goBack);playerBack.Controls.Add(goHome);
  playbackTimer=new System.Windows.Forms.Timer(){Interval=400};playbackTimer.Tick+=(s,e)=>UpdatePlayback();playbackTimer.Start();
 }
 GlyphButton MakeGlyph(string glyph,string name,Action action){var button=new GlyphButton(glyph,name);buttonHints.SetToolTip(button,name);button.Click+=(s,e)=>{lastActivity=DateTime.UtcNow;action();};return button;}
 void RefreshOverlays(){if(sceneUpdateDepth>0)return;if(overlay==null||playerBack==null||closingCinema)return;bool active=playbackScreen!=null&&playbackScreen.Visible;var owner=this;if(!active||owner.WindowState==FormWindowState.Minimized||!owner.Visible){HideOverlays();return;}bool appActive=ApplicationForeground()&&owner.Enabled;if(!appActive&&!Environment.GetCommandLineArgs().Contains("--smoke-test")){HideOverlays();return;}
  bool usingControls = overlay.Visible && overlay.Bounds.Contains(Cursor.Position)
   || playerBack.Visible && playerBack.Bounds.Contains(Cursor.Position);
  chromeHidden=!recordDialog&&!usingControls&&!seeking&&(DateTime.UtcNow-lastActivity).TotalSeconds>3;var rect=videoSurface.RectangleToScreen(videoSurface.ClientRectangle);if(rect.Width<100||rect.Height<100)return;
  if(chromeHidden){HidePlayerPanels();RefreshEpisodePrompts(rect,false);SetPlayerCursorHidden(VideoHit(Cursor.Position));return;}SetPlayerCursorHidden(false);int height=Math.Min(270,Math.Max(220,rect.Height/4));overlay.Bounds=new Rectangle(rect.X+12,rect.Bottom-height-12,Math.Max(300,rect.Width-24),height);int buttonWidth=Math.Max(36,Math.Min(104,(rect.Width-290)/10));foreach(var button in new GlyphButton[]{fullscreenButton,monitorButton,recordButton,muteButton,settingsButton,subtitleButton,aspectButton,jumpForward,(GlyphButton)pauseButton,jumpBack})button.Width=buttonWidth;playerBack.Location=new Point(rect.X+14,rect.Y+14);ShowPlayerOverlay(overlay);
  ShowPlayerOverlay(playerBack);
  RefreshEpisodePrompts(rect,true);
 }
 void ShowPlayerOverlay(FloatingPanel panel) {
  if (panel.Owner != this) panel.Owner = this;
  bool topMost = TopMost;
  bool show = !panel.Visible;
  bool changedLevel = panel.TopMost != topMost;
  if (changedLevel) panel.TopMost = topMost;
  if (show) panel.Show();
  if (show || changedLevel)
   SetWindowPos(panel.Handle, new IntPtr(topMost ? -1 : -2), 0, 0, 0, 0, 0x0213);
 }

 void HidePlayerPanels() {
  bool restoreFocus = ApplicationForeground() &&
   ((overlay != null && overlay.Visible) || (playerBack != null && playerBack.Visible));
  if (overlay != null && overlay.Visible) overlay.Hide();
  if (playerBack != null && playerBack.Visible) playerBack.Hide();
  if (restoreFocus && Visible && Enabled && !closingCinema) Activate();
 }

 void HideOverlays() {
  SetPlayerCursorHidden(false);
  HidePlayerPanels();
  HideEpisodePrompts();
 }
 void UpdatePlayback(){if(engine==null)return;int state=engine.State;var pause=pauseButton as GlyphButton;pause.Glyph=state==4||state==6||state==5?"play":"pause";pause.Invalidate();bool canSeek=engine.Seekable&&recorder==null;jumpBack.Enabled=jumpForward.Enabled=seek.Enabled=canSeek;if(!seeking)seek.Value=Math.Max(0,Math.Min(1000,(int)(engine.Position*1000)));playbackTime.Text=Clock(engine.Time);endTime.Text=engine.Length>0?Clock(engine.Length):"AO VIVO";recordButton.Marked=recorder!=null;recordButton.Invalidate();if(recorder!=null&&recorder.State==7&&!recordDialog){MessageBox.Show(this,"O provedor ou o formato não permitiu gravar o trecho. A reprodução continua disponível.","Gravação");DiscardRecording();}if(state==7)status.Text="Falha ao reproduzir esta mídia no VLC.";UpdateEpisodePlayback(state);}
 async Task StartMedia(Entry entry){
  if(recorder!=null&&!FinishRecording())return;vlc=FindVlc(vlc);if(vlc==null&&!SelectVlc())return;currentMedia=entry;BeginEpisode(entry);currentUrl=entry.Url??host+"/"+(entry.FavoriteTarget!=null?"series":kind=="vod"?"movie":kind)+"/"+Esc(username)+"/"+Esc(password)+"/"+Esc(entry.Id)+"."+Esc(entry.Extension);
  try{ShowPlayback();if(engine==null)engine=new EmbeddedVlc(vlc,false);engine.SetWindow(videoSurface.Handle);engine.Volume(volume.Value);engine.Mute(muted);engine.Play(currentUrl);mediaTitle.Text=entry.Name;playingMetadata.Text=entry.Name+Environment.NewLine+(entry.Details??new MediaDetails()).Summary;ReplaceCover(playingCover,logoImage);lastActivity=DateTime.UtcNow;var image=await LoadArtwork(entry.Details==null?entry.Icon:entry.Details.Cover,false);if(currentMedia==entry&&!closingCinema)ReplaceCover(playingCover,image??logoImage);else if(image!=null)image.Dispose();}
  catch(Exception ex){episodeCancelled=true;if(MessageBox.Show(this,(ex is InvalidOperationException?ex.Message:"Não foi possível iniciar o VLC interno.")+"\nAbrir no VLC externo?","XCIPTV-PC",MessageBoxButtons.YesNo)==DialogResult.Yes)try{ProcessExternal(currentUrl);}catch{MessageBox.Show("Confira a instalação do VLC.");}}
 }
 void ProcessExternal(string url){System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(vlc,"--no-one-instance --play-and-exit \""+url.Replace("\"","%22")+"\""){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(vlc)});}
 void Jump(long amount){if(engine!=null&&engine.Seekable&&engine.Length>0&&recorder==null)engine.Position=(float)Math.Max(0,Math.Min(engine.Length-1,engine.Time+amount))/engine.Length;}
 void CycleAspect(){if(engine==null)return;aspectMode=(aspectMode+1)%5;string[] aspects={"","16:9","4:3","",""};float[] zoom={0,0,0,1.25f,1.5f};engine.Aspect(aspects[aspectMode],zoom[aspectMode]);buttonHints.Show(new[]{"Proporção original","16:9","4:3","Zoom 125%","Zoom 150%"}[aspectMode],aspectButton,0,-25,2000);}
 void ShowSubtitles(){if(engine==null)return;var menu=new ContextMenuStrip();menu.Items.Add("Desativar legendas",null,(s,e)=>engine.Subtitle(-1));foreach(var track in engine.Subtitles()){int id=track.Key;if(id<0)continue;menu.Items.Add(track.Value,null,(s,e)=>engine.Subtitle(id));}if(menu.Items.Count==1)menu.Items.Add("Sem legendas nesta mídia").Enabled=false;menu.Items.Add("Abrir arquivo de legenda…",null,(s,e)=>{using(var dialog=new OpenFileDialog(){Filter="Legendas|*.srt;*.ass;*.ssa;*.vtt;*.sub|Todos os arquivos|*.*"})if(dialog.ShowDialog(this)==DialogResult.OK)engine.AddSubtitle(new Uri(dialog.FileName).AbsoluteUri);});menu.Closed+=(s,e)=>{lastActivity=DateTime.UtcNow;};menu.Show(subtitleButton,new Point(0,0));}
 async void ShowPlayerSettings() {
  bool checkUpdate = false, configureEpisode = false;
  recordDialog = true;
  try {
   using (var dialog = new Form {
    Text = "Configurações gerais", ClientSize = new Size(450, 535),
    StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
    MaximizeBox = false, MinimizeBox = false, BackColor = Color.FromArgb(9,27,44), ForeColor = Color.White
   }) {
    var label = new Label { Text = "Volume", Location = new Point(20,20), AutoSize = true };
    var slider = new TrackBar { Minimum = 0, Maximum = 100, Value = volume.Value,
     Location = new Point(20,45), Width = 360, TickStyle = TickStyle.None };
    slider.ValueChanged += (s,e) => volume.Value = slider.Value;
    var aspect = PlayerButton("Proporção / zoom",170);
    aspect.Location = new Point(20,100);
    aspect.Click += (s,e) => CycleAspect();
    var full = PlayerButton(cinemaFullscreen ? "Sair da tela cheia" : "Tela cheia (Esc sai)",180);
    full.Location = new Point(205,100);
    full.Click += (s,e) => { dialog.Close(); ToggleFullscreen(); };
    var update = PlayerButton("Verificar atualização",365);
    update.Location = new Point(20,147);
    update.Click += (s,e) => { checkUpdate = true; dialog.Close(); };
    var borderless = new CheckBox {
     Text = "Modo janela sem bordas no player", AutoSize = true,
     Location = new Point(20,191), Checked = borderlessPlayerWindow
    };
    borderless.CheckedChanged += (s,e) => {
     borderlessPlayerWindow = borderless.Checked;
     if (!cinemaFullscreen) ApplyPlayerWindowBorder();
     SavePreferences();
    };
    var autoplay = new CheckBox { Text = "Reproduzir próximo episódio automaticamente", AutoSize = true, Location = new Point(20,235), Checked = autoEpisodes };
    autoplay.CheckedChanged += (s,e) => { autoEpisodes=autoplay.Checked; episodeCountdown=-1; SaveEpisodePreferences(); UpdateEpisodeControls(); };
    var credits = new CheckBox { Text = "Antecipar próximo no início dos créditos", AutoSize = true, Location = new Point(20,267), Checked = autoCredits };
    credits.CheckedChanged += (s,e) => { autoCredits=credits.Checked; episodeCountdown=-1; SaveEpisodePreferences(); UpdateEpisodeControls(); };
    var estimates=new CheckBox {Text="Usar tempos aproximados sem marcações",AutoSize=true,Location=new Point(20,299),Checked=useEstimatedSkips};
    estimates.CheckedChanged+=(s,e)=>{useEstimatedSkips=estimates.Checked;episodeCountdown=-1;ResolveEpisodeMarkers();SaveEpisodePreferences();UpdateEpisodeControls();};
    var autoEstimates=new CheckBox {Text="Passagem automática também por estimativa",AutoSize=true,Location=new Point(20,331),Checked=autoEstimatedCredits};
    autoEstimates.CheckedChanged+=(s,e)=>{autoEstimatedCredits=autoEstimates.Checked;episodeCountdown=-1;SaveEpisodePreferences();UpdateEpisodeControls();};
    var episodeSettings=PlayerButton("Abertura e créditos desta série…",365);
    episodeSettings.Location=new Point(20,380);episodeSettings.Enabled=episodeQueue.Count>0 && playbackScreen.Visible && engine!=null;
    episodeSettings.Click+=(s,e)=>{configureEpisode=true;dialog.Close();};
    var diagnostics=PlayerButton("Copiar diagnóstico de reprodução",365);
    diagnostics.Location=new Point(20,420);diagnostics.Enabled=playbackScreen.Visible && engine!=null;
    diagnostics.Click+=(s,e)=>{try{Clipboard.SetText(EpisodeDiagnostics());diagnostics.Text="Diagnóstico copiado";}catch{MessageBox.Show(dialog,EpisodeDiagnostics(),"Reprodução");}};
    var note = new Label {
     Text = "Atalhos: espaço pausa/continua; ← / → salta 1 minuto; F11 tela cheia.\nA gravação usa uma segunda conexão com o provedor.",
     Location = new Point(20,475), Size = new Size(400,45)
    };
    dialog.Controls.AddRange(new Control[] { label, slider, aspect, full, update, borderless, autoplay, credits, estimates, autoEstimates, episodeSettings, diagnostics, note });
    dialog.ShowDialog(this);
   }
  } finally {
   recordDialog = false;
   lastActivity = DateTime.UtcNow;
  }
  if (configureEpisode) ShowEpisodeOptions();
  else if (checkUpdate) await CheckForProgramUpdate(true);
 }

 void ReturnFromPlayer(){if(recorder!=null&&!FinishRecording())return;StopPlayback();if(playerReturnPage==detailsScreen&&detailEntry!=null){RenderDetails(detailEntry);ChangePage(detailsScreen,()=>AttachHome(detailsScreen));}else ShowBrowser();if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();Focus();}
 void StopPlayback(){CancelEpisodePlayback();if(recorder!=null)FinishRecording();if(engine!=null)engine.Stop();HideOverlays();if(mediaTitle!=null)mediaTitle.Text="Selecione um canal, filme ou episódio";}
 FormWindowState beforeFullscreenState;
 FormBorderStyle normalWindowBorder;
 bool playerWindowBorderSaved;
 Rectangle beforeFullscreenBounds;
 Size beforeFullscreenMinimum;
 bool beforeFullscreenTopMost;
 Control playerReturnPage;

 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 struct MonitorRectangle {
  public int Left, Top, Right, Bottom;
 }

 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 struct MonitorInfo {
  public int Size;
  public MonitorRectangle Monitor, Work;
  public int Flags;
 }

 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
 [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint="GetMonitorInfoW")]
 static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

 Rectangle CurrentMonitorBounds() {
  var info = new MonitorInfo();
  info.Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MonitorInfo));
  if (GetMonitorInfo(MonitorFromWindow(Handle, 2), ref info))
   return Rectangle.FromLTRB(info.Monitor.Left, info.Monitor.Top, info.Monitor.Right, info.Monitor.Bottom);
  return Screen.FromHandle(Handle).Bounds;
 }

 void ApplyPlayerWindowBorder() {
  if (cinemaFullscreen) return;
  if (!playerWindowBorderSaved) {
   normalWindowBorder = FormBorderStyle;
   playerWindowBorderSaved = true;
  }
  FormBorderStyle = playbackScreen.Visible && borderlessPlayerWindow ? FormBorderStyle.None : normalWindowBorder;
 }

 void PlaceFullscreen(Rectangle monitor) {
  Bounds = monitor;
  SetWindowPos(Handle, new IntPtr(-1), monitor.X, monitor.Y, monitor.Width, monitor.Height, 0x0030);
 }

 static Rectangle MoveWindowBounds(Rectangle window, Rectangle from, Rectangle to) {
  int width = Math.Min(window.Width, to.Width);
  int height = Math.Min(window.Height, to.Height);
  int left = Math.Max(to.Left, Math.Min(to.Right - width, to.Left + window.Left - from.Left));
  int top = Math.Max(to.Top, Math.Min(to.Bottom - height, to.Top + window.Top - from.Top));
  return new Rectangle(left, top, width, height);
 }

 void MovePlayerToNextMonitor() {
  var screens = Screen.AllScreens;
  if (screens.Length < 2) {
   MessageBox.Show(this, "O Windows detectou apenas um monitor.", "XCIPTV-PC");
   return;
  }
  var currentBounds = CurrentMonitorBounds();
  int index = Array.FindIndex(screens, screen => screen.Bounds == currentBounds);
  if (index < 0) index = Array.FindIndex(screens, screen => screen.DeviceName == Screen.FromHandle(Handle).DeviceName);
  var current = screens[Math.Max(0, index)];
  var next = screens[(Math.Max(0, index) + 1) % screens.Length];
  HideOverlays();
  FreezeWindow(true);
  try {
   if (cinemaFullscreen) {
    beforeFullscreenBounds = MoveWindowBounds(beforeFullscreenBounds, current.WorkingArea, next.WorkingArea);
    PlaceFullscreen(next.Bounds);
   } else {
    var state = WindowState;
    var window = state == FormWindowState.Normal ? Bounds : RestoreBounds;
    WindowState = FormWindowState.Normal;
    Bounds = MoveWindowBounds(window, current.WorkingArea, next.WorkingArea);
    WindowState = state;
   }
  } finally {
   FreezeWindow(false);
  }
  lastActivity = DateTime.UtcNow;
  RefreshOverlays();
 }

 void ToggleFullscreen() {
  if (cinemaFullscreen) {
   ExitFullscreen();
   return;
  }
  if (!playerWindowBorderSaved) ApplyPlayerWindowBorder();
  // Capture the current monitor before restoring a maximized window.
  Rectangle monitor = CurrentMonitorBounds();
  beforeFullscreenState = WindowState;
  beforeFullscreenBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
  beforeFullscreenMinimum = MinimumSize;
  beforeFullscreenTopMost = TopMost;

  HideOverlays();
  FreezeWindow(true);
  try {
   cinemaFullscreen = true;
   UpdateHomeFullscreenButton();
   UpdateCatalogScale();
   fullscreenButton.Glyph = "window";
   fullscreenButton.Invalidate();
   WindowState = FormWindowState.Normal;
   MinimumSize = Size.Empty;
   FormBorderStyle = FormBorderStyle.None;
   TopMost = true;
   PlaceFullscreen(monitor);
  } finally {
   FreezeWindow(false);
  }
 }

 void ExitFullscreen() {
  if (!cinemaFullscreen) return;
  FreezeWindow(true);
  try {
   cinemaFullscreen = false;
   UpdateHomeFullscreenButton();
   UpdateCatalogScale();
   fullscreenButton.Glyph = "fullscreen";
   fullscreenButton.Invalidate();
   TopMost = beforeFullscreenTopMost;
   if (playbackScreen.Visible) ApplyPlayerWindowBorder();
   else { FormBorderStyle = normalWindowBorder; playerWindowBorderSaved = false; }
   MinimumSize = beforeFullscreenMinimum;
   Bounds = beforeFullscreenBounds;
   WindowState = beforeFullscreenState;
  } finally {
   FreezeWindow(false);
  }
  lastActivity = DateTime.UtcNow;
  RefreshOverlays();
 }
 void PlayerKeys(KeyEventArgs e){lastActivity=DateTime.UtcNow;if(e.KeyCode==Keys.Escape&&cinemaFullscreen){ExitFullscreen();e.Handled=true;}else if(e.KeyCode==Keys.F11){ToggleFullscreen();e.Handled=true;}else if(e.KeyCode==Keys.Space){TogglePause();e.Handled=true;}else if(e.KeyCode==Keys.Left){Jump(-60000);e.Handled=true;}else if(e.KeyCode==Keys.Right){Jump(60000);e.Handled=true;}}
 enum RemoteDirection { None, Left, Up, Right, Down, Confirm, Tv, Player, Mouse }
 enum RemoteMode { Tv, Player, Mouse }
 RemoteMode remoteMode = RemoteMode.Tv;
 Button remoteButton;
 Control remoteRegion;

 static RemoteDirection RemoteMediaCommand(int command) {
  switch (command) {
   case 12: case 50: return RemoteDirection.Left;
   case 10: return RemoteDirection.Up;
   case 11: case 49: return RemoteDirection.Right;
   case 9: return RemoteDirection.Down;
   case 14: return RemoteDirection.Confirm;
   case 13: return RemoteDirection.Tv;
   case 16: return RemoteDirection.Player;
   case 31: return RemoteDirection.Mouse;
   default: return RemoteDirection.None;
  }
 }

 protected override void WndProc(ref Message message) {
  if (message.Msg == 0x0319 && Enabled && ApplicationForeground()) {
   int command = (int)((message.LParam.ToInt64() >> 16) & 0x0fff);
   if (HandleRemote(RemoteMediaCommand(command))) {
    message.Result = new IntPtr(1);
    return;
   }
  }
  base.WndProc(ref message);
 }

 IEnumerable<Button> RemoteButtons(Control parent) {
  foreach (Control child in parent.Controls) {
   if (!child.Visible || !child.Enabled) continue;
   var button = child as Button;
   if (button != null) yield return button;
   else foreach (var descendant in RemoteButtons(child)) yield return descendant;
  }
 }

 void SelectRemoteControl(Control target) {
  if (remoteButton != null) {
   remoteButton.FlatAppearance.BorderSize = remoteButton is HomeTile || remoteButton is GlyphButton ? 0 : 1;
   remoteButton.Invalidate();
  }
  remoteRegion = target;
  remoteButton = target as Button;
  if (remoteButton == null) return;
  remoteButton.FlatAppearance.BorderColor = Color.Gold;
  remoteButton.FlatAppearance.BorderSize = 3;
  remoteButton.Invalidate();
  var scrolling = remoteButton.Parent as ScrollableControl;
  if (scrolling != null && scrolling.AutoScroll) scrolling.ScrollControlIntoView(remoteButton);
 }

 bool HandleRemote(RemoteDirection direction) {
  if (direction == RemoteDirection.None || !Enabled || closingCinema || recordDialog) return false;
  if (direction == RemoteDirection.Tv || direction == RemoteDirection.Player || direction == RemoteDirection.Mouse) {
   remoteMode = direction == RemoteDirection.Tv ? RemoteMode.Tv :
    direction == RemoteDirection.Player ? RemoteMode.Player : RemoteMode.Mouse;
   SelectRemoteControl(null);
   Text = "XCIPTV-PC — Controle: " + (remoteMode == RemoteMode.Tv ? "TV" : remoteMode == RemoteMode.Player ? "Player" : "Mouse");
   if (playbackScreen.Visible) {
    lastActivity = DateTime.UtcNow;
    RefreshOverlays();
    buttonHints.Show("Modo " + remoteMode, overlay, 16, 12, 1700);
   }
   return true;
  }
  if (remoteMode == RemoteMode.Mouse) return false;
  if (busy) return true;
  if (remoteMode == RemoteMode.Player) {
   if (!playbackScreen.Visible || engine == null) return false;
   lastActivity = DateTime.UtcNow;
   RefreshOverlays();
   switch (direction) {
    case RemoteDirection.Up: volume.Value = Math.Min(volume.Maximum, volume.Value + 5); break;
    case RemoteDirection.Down: volume.Value = Math.Max(volume.Minimum, volume.Value - 5); break;
    case RemoteDirection.Left: Jump(-60000); break;
    case RemoteDirection.Right: Jump(60000); break;
    case RemoteDirection.Confirm: TogglePause(); break;
   }
   return true;
  }
  bool playing = playbackScreen.Visible;
  bool catalogOpen = catalog.Visible;
  if (playing) {
   lastActivity = DateTime.UtcNow;
   RefreshOverlays();
  }
  Control page = playing ? (Control)overlay : catalogOpen ? catalog :
   homeScreen.Visible ? (Control)homeScreen : detailsScreen.Visible ? detailsScreen : loginScreen;
  var candidates = RemoteButtons(page).Cast<Control>().ToList();
  if (playing) {candidates.AddRange(RemoteButtons(playerBack));candidates.AddRange(RemoteButtons(introPrompt));candidates.AddRange(RemoteButtons(nextEpisodePrompt));}
  if (catalogOpen) {
   if (categorySide.Visible && categorySide.Enabled && categorySide.Items.Count > 0) candidates.Add(categorySide);
   if (items.Items.Count > 0) candidates.Add(items);
  }
  if (candidates.Count == 0) return false;
  if (!candidates.Contains(remoteRegion)) {
   SelectRemoteControl(playing ? pauseButton : catalogOpen && candidates.Contains(items) ? (Control)items : candidates[0]);
   if (remoteRegion == items && items.SelectedItem == null) items.MoveRemoteSelection(0, 0);
   if (direction != RemoteDirection.Confirm) return true;
  }
  if (direction == RemoteDirection.Confirm) {
   if (remoteRegion == items) {
    if (items.SelectedItem == null) items.MoveRemoteSelection(0, 0);
    Play();
   } else if (remoteRegion == categorySide) {
    if (categorySide.SelectedIndex < 0) categorySide.SelectedIndex = 0;
    if (items.Items.Count > 0) { SelectRemoteControl(items); items.MoveRemoteSelection(0, 0); }
   } else if (remoteButton != null) remoteButton.PerformClick();
   return true;
  }
  if (remoteRegion == categorySide && (direction == RemoteDirection.Up || direction == RemoteDirection.Down)) {
   categorySide.Focus();
   categorySide.SelectedIndex = Math.Max(0, Math.Min(categorySide.Items.Count - 1,
    categorySide.SelectedIndex + (direction == RemoteDirection.Up ? -1 : 1)));
   return true;
  }
  if (remoteRegion == items && (direction != RemoteDirection.Left || !items.RemoteAtLeftEdge)) {
   items.MoveRemoteSelection(direction == RemoteDirection.Left ? -1 : direction == RemoteDirection.Right ? 1 : 0,
    direction == RemoteDirection.Up ? -1 : direction == RemoteDirection.Down ? 1 : 0);
   return true;
  }
  Rectangle bounds = remoteRegion.RectangleToScreen(remoteRegion.ClientRectangle);
  int x = bounds.Left + bounds.Width / 2, y = bounds.Top + bounds.Height / 2;
  Control best = null;
  double bestScore = double.MaxValue;
  bool horizontal = direction == RemoteDirection.Left || direction == RemoteDirection.Right;
  foreach (Control candidate in candidates) {
   if (candidate == remoteRegion) continue;
   Rectangle rect = candidate.RectangleToScreen(candidate.ClientRectangle);
   int dx = rect.Left + rect.Width / 2 - x, dy = rect.Top + rect.Height / 2 - y;
   int forward = direction == RemoteDirection.Left ? -dx : direction == RemoteDirection.Right ? dx :
    direction == RemoteDirection.Up ? -dy : dy;
   if (forward <= 0) continue;
   double score = forward + 3.0 * Math.Abs(horizontal ? dy : dx);
   if (score < bestScore) { best = candidate; bestScore = score; }
  }
  if (best != null) {
   SelectRemoteControl(best);
   if (best == items && items.SelectedItem == null) items.MoveRemoteSelection(0, 0);
   if (best == categorySide) categorySide.Focus();
  }
  return true;
 }

 bool ForwardPlayerMediaCommand(int command) {
  return ApplicationForeground() && HandleRemote(RemoteMediaCommand(command));
 }

 static RemoteDirection RemoteKey(Keys key) {
  switch (key) {
   case Keys.MediaPreviousTrack: return RemoteDirection.Left;
   case Keys.MediaNextTrack: return RemoteDirection.Right;
   case Keys.VolumeUp: return RemoteDirection.Up;
   case Keys.VolumeDown: return RemoteDirection.Down;
   case Keys.MediaPlayPause: return RemoteDirection.Confirm;
   case Keys.MediaStop: return RemoteDirection.Tv;
   case Keys.SelectMedia: return RemoteDirection.Player;
   case Keys.F6: return RemoteDirection.Tv;
   case Keys.F7: return RemoteDirection.Player;
   case Keys.F8: return RemoteDirection.Mouse;
   default: return RemoteDirection.None;
  }
 }

 delegate IntPtr PlayerKeyboardHook(int code, IntPtr message, IntPtr data);
 [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError=true)]
 static extern IntPtr SetWindowsHookEx(int id, PlayerKeyboardHook callback, IntPtr module, uint thread);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool UnhookWindowsHookEx(IntPtr hook);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
 [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern IntPtr GetModuleHandle(string name);
 IntPtr playerRemoteHook;
 PlayerKeyboardHook playerRemoteCallback;
 readonly HashSet<Keys> capturedMediaKeys = new HashSet<Keys>();

 void InstallPlayerRemoteHook() {
  playerRemoteCallback = RoutePlayerMediaKey;
  playerRemoteHook = SetWindowsHookEx(13, playerRemoteCallback, GetModuleHandle(null), 0);
 }

 IntPtr RoutePlayerMediaKey(int code, IntPtr message, IntPtr data) {
  if (code >= 0) {
   var key = (Keys)System.Runtime.InteropServices.Marshal.ReadInt32(data);
   var direction = key >= Keys.F6 && key <= Keys.F8 ? RemoteDirection.None : RemoteKey(key);
   int flags = System.Runtime.InteropServices.Marshal.ReadInt32(data, 8);
   if (key == Keys.F4 && (flags & 0x30) == 0x30) direction = RemoteDirection.Mouse;
   if (key == Keys.F4 && capturedMediaKeys.Contains(key)) direction = RemoteDirection.Mouse;
   if (direction != RemoteDirection.None) {
    int eventType = message.ToInt32();
    if ((eventType == 0x101 || eventType == 0x105) && capturedMediaKeys.Remove(key)) return new IntPtr(1);
    if ((eventType == 0x100 || eventType == 0x104) &&
        (direction >= RemoteDirection.Tv || (playbackScreen.Visible && remoteMode != RemoteMode.Mouse)) &&
        Enabled && !recordDialog && !closingCinema && ApplicationForeground()) {
     if (capturedMediaKeys.Add(key) || (direction < RemoteDirection.Confirm))
      BeginInvoke(new Action(() => {
       if (ApplicationForeground()) HandleRemote(direction);
      }));
     return new IntPtr(1);
    }
   }
  }
  return CallNextHookEx(playerRemoteHook, code, message, data);
 }

 protected override bool ProcessCmdKey(ref Message message, Keys keyData) {
  RemoteDirection remote = RemoteKey(keyData);
  if (HandleRemote(remote)) return true;
  if (keyData == Keys.F11 || (keyData == Keys.Escape && cinemaFullscreen)) {
   ToggleFullscreen();
   return true;
  }
  return base.ProcessCmdKey(ref message, keyData);
 }
 protected override void OnKeyDown(KeyEventArgs e){if(playbackScreen!=null&&playbackScreen.Visible)PlayerKeys(e);base.OnKeyDown(e);}
 void ToggleRecording(){if(recorder!=null){FinishRecording();return;}if(engine==null||currentUrl==null||engine.State!=3)return;recordPath=Path.Combine(Path.GetTempPath(),"XCIPTV-"+Guid.NewGuid().ToString("N")+".ts");try{recorder=new EmbeddedVlc(vlc,false,true);recorder.Record(currentUrl,recordPath,engine.Seekable?engine.Time:0);recordStarted=DateTime.UtcNow;buttonHints.Show("Gravando. Clique novamente para terminar e salvar.",recordButton,0,-30,3500);}catch{DiscardRecording();MessageBox.Show(this,"Não foi possível iniciar a gravação. O formato ou o limite de conexões do provedor pode impedir esta função.","Gravação");}}
 bool FinishRecording(){if(recorder==null)return true;if(recordDialog)return false;recordDialog=true;try{recorder.Stop();recorder.Dispose();recorder=null;if(engine!=null)engine.Pause(true);if(!File.Exists(recordPath)||new FileInfo(recordPath).Length<188){MessageBox.Show(this,"Nenhum trecho válido foi recebido. O provedor pode limitar conexões ou o formato pode não permitir gravação.","Gravação");DiscardRecording();return true;}if(MessageBox.Show(this,"Deseja salvar o trecho gravado?","Salvar gravação",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){using(var dialog=new SaveFileDialog(){Title="Salvar trecho gravado",InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),Filter="Vídeo MPEG-TS (*.ts)|*.ts",DefaultExt="ts",AddExtension=true,FileName=SafeFileName(currentMedia==null?"Trecho":currentMedia.Name)+" - "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")+".ts"}){if(dialog.ShowDialog(this)==DialogResult.OK){File.Copy(recordPath,dialog.FileName,true);MessageBox.Show(this,"Trecho salvo.","Gravação");}}}DiscardRecording();return true;}catch{MessageBox.Show(this,"Não foi possível salvar. O trecho temporário será mantido em:\n"+recordPath,"Gravação");return false;}finally{recordDialog=false;lastActivity=DateTime.UtcNow;}}
 static string SafeFileName(string name){foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');return name.Length>100?name.Substring(0,100):name;}
 void DiscardRecording(){if(recorder!=null){recorder.Dispose();recorder=null;}try{if(recordPath!=null&&File.Exists(recordPath))File.Delete(recordPath);}catch{}recordPath=null;}
 void CloseCinema(){if(playerRemoteHook!=IntPtr.Zero){UnhookWindowsHookEx(playerRemoteHook);playerRemoteHook=IntPtr.Zero;}SetPlayerCursorHidden(false);if(recorder!=null)FinishRecording();if(wheelRouter!=null)wheelRouter.Dispose();closingCinema=true;if(cinemaTimer!=null)cinemaTimer.Dispose();if(overlay!=null)overlay.Dispose();if(playerBack!=null)playerBack.Dispose();if(introPrompt!=null)introPrompt.Dispose();if(nextEpisodePrompt!=null)nextEpisodePrompt.Dispose();scrollHint.Dispose();buttonHints.Dispose();}
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
 void DisableWindowAnimations(){try{int disabled=1;DwmSetWindowAttribute(Handle,3,ref disabled,4);}catch{}}
 int sceneUpdateDepth;
 // Buffer the WinForms pages independently of the native VLC surface.
 sealed class BufferedPage : Panel {
  public BufferedPage() { DoubleBuffered = true; }
  protected override CreateParams CreateParams {
   get { var parameters = base.CreateParams; parameters.ExStyle |= 0x02000000; return parameters; }
  }
 }

 sealed class BufferedCatalog : TableLayoutPanel {
  public BufferedCatalog() { DoubleBuffered = true; }
  protected override CreateParams CreateParams {
   get { var parameters = base.CreateParams; parameters.ExStyle |= 0x02000000; return parameters; }
  }
 }

 void FreezeWindow(bool freeze) {
  sceneUpdateDepth = freeze ? sceneUpdateDepth + 1 : Math.Max(0, sceneUpdateDepth - 1);
  if (sceneUpdateDepth == 0) Invalidate(true);
 }

 void ChangePage(Control target, Action prepare) {
  FreezeWindow(true);
  SuspendLayout();
  target.SuspendLayout();
  try {
   SelectRemoteControl(null);
   HideOverlays();
   if (!cinemaFullscreen && target != playbackScreen && playerWindowBorderSaved) {
    FormBorderStyle = normalWindowBorder;
    playerWindowBorderSaved = false;
   }
   AcceptButton = null;
   target.BringToFront();
   target.Visible = true;
   prepare();
   foreach (Control page in new Control[] { catalog, loginScreen, loadingScreen, homeScreen, playbackScreen, detailsScreen })
    if (page != null && page != target) page.Visible = false;
  } finally {
   target.ResumeLayout(true);
   ResumeLayout(true);
   FreezeWindow(false);
  }
 }
 void InitializeNavigation(){HandleCreated+=(s,e)=>DisableWindowAnimations();if(IsHandleCreated)DisableWindowAnimations();var context=new ContextMenuStrip(){ShowImageMargin=false};var item=new ToolStripMenuItem();context.Items.Add(item);var schedule=context.Items.Add("Ver programação");schedule.Click+=async(s,e)=>await Guide();Entry target=null;string section=null;context.Opening+=(s,e)=>{target=items.SelectedItem as Entry;section=kind;schedule.Visible=kind=="live"&&host!=null&&target!=null&&target.Url==null;if(target==null){e.Cancel=true;return;}item.Text=favorites.Contains(FavoriteKey(target,section))?"☆ Remover dos favoritos":"★ Adicionar aos favoritos";};item.Click+=(s,e)=>{if(target!=null)ToggleFavorite(target,section);};items.ContextMenuStrip=context;FormClosed+=(s,e)=>context.Dispose();}
 void FavoriteNavigationTest(){var oldFavorites=favorites;var oldEntries=entries;string oldKind=kind;int oldMode=mode.SelectedIndex;try{favorites=new HashSet<string>();var one=new Entry(){Id="scope-test",Name="Um",Category="one"};var two=new Entry(){Id="other-test",Name="Dois",Category="two"};if(FavoriteKey(one,"live")==FavoriteKey(one,"vod")||FavoriteKey(one,"vod")==FavoriteKey(one,"series"))throw new Exception("Favorite sections overlap");favorites.Add(FavoriteKey(two,"vod"));entries=new List<Entry>{one,two};kind="vod";suppressMode=true;mode.SelectedIndex=3;suppressMode=false;Filter();if(items.Items.Count!=1||items.Items[0]!=two)throw new Exception("Favorites still limited to selected genre");items.SelectAt(new Point(20,20));if(items.SelectedItem!=two)throw new Exception("Context target selection failed");kind="live";Filter();if(items.Items.Count!=0)throw new Exception("Film favorite leaked into live TV");var episode=new Entry(){Id="episode",FavoriteTarget=one};if(FavoriteKey(episode,"series")!=FavoriteKey(one,"series"))throw new Exception("Series favorite target failed");}finally{favorites=oldFavorites;entries=oldEntries;kind=oldKind;suppressMode=true;mode.SelectedIndex=oldMode;suppressMode=false;Filter();}TestTrace("section favorites and context target passed");}
 void InputRegressionTest(){FavoriteNavigationTest();
  ShowBrowser();categorySide.BeginUpdate();categorySide.Items.Clear();for(int i=0;i<100;i++)categorySide.Items.Add("Gênero "+i);categorySide.EndUpdate();search.Focus();var point=categorySide.PointToScreen(new Point(20,40));if(!wheelRouter.Route(point,-120)||categorySide.TopIndex==0)throw new Exception("Unfocused category wheel failed");Application.DoEvents();if(categorySide.TopIndex==0)throw new Exception("Category wheel was reset");wheelRouter.Route(point,120);if(categorySide.TopIndex!=0)throw new Exception("Category reverse wheel failed");items.CacheStabilityTest();TestTrace("wheel and visible cover cache passed");
 }
 [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint="SendMessageW")]
 static extern IntPtr SendRemoteMessage(IntPtr target, int message, IntPtr wParam, IntPtr lParam);
 void SendRemoteTestCommand(int command) {
  if (SendRemoteMessage(overlay.Handle, 0x0319, overlay.Handle, new IntPtr(command << 16)) != new IntPtr(1))
   throw new Exception("Player overlay did not handle remote command");
 }

 static void WaitUi(int milliseconds){var until=DateTime.UtcNow.AddMilliseconds(milliseconds);while(DateTime.UtcNow<until){Application.DoEvents();System.Threading.Thread.Sleep(15);}}
 public static void InputPlaybackTest(string executable){string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".avi");try{EmbeddedVlc.WriteVideo(path,160);using(var window=new XCIPTVPC()){
  window.Show();window.Activate();window.ShowHome();window.homeFullscreenButton.PerformClick();window.ShowPlayback();window.engine=new EmbeddedVlc(executable,true);window.engine.SetWindow(window.videoSurface.Handle);window.engine.Play(new Uri(path).AbsoluteUri);for(int i=0;i<80&&window.engine.Time<100;i++)WaitUi(100);if(window.engine.State!=3)throw new Exception("Input test playback failed");WaitUi(100);if(!window.cinemaFullscreen||!window.overlay.Visible||!window.overlay.TopMost)throw new Exception("Home fullscreen player controls missing");var buttonPoint=window.fullscreenButton.PointToScreen(new Point(window.fullscreenButton.Width/2,window.fullscreenButton.Height/2));var buttonHit=NativePointer.WindowAt(buttonPoint);if(buttonHit!=window.fullscreenButton.Handle&&!NativePointer.Child(window.overlay.Handle,buttonHit))throw new Exception("Fullscreen controls are behind video");var surface=window.videoSurface.RectangleToScreen(window.videoSurface.ClientRectangle);var point=new Point(surface.Left+surface.Width/2,surface.Top+surface.Height/3);Cursor.Position=point;WaitUi(100);if(!window.VideoHit(point))throw new Exception("Native video hit-test failed");if(!window.ApplicationForeground())throw new Exception("Native foreground detection failed");window.lastPointer=point;window.lastActivity=DateTime.UtcNow.AddSeconds(-5);window.RefreshOverlays();if(window.overlay.Visible)throw new Exception("Input test idle controls did not hide");Cursor.Position=new Point(point.X+30,point.Y);for(int i=0;i<10&&!window.overlay.Visible;i++)WaitUi(100);if(!window.overlay.Visible)throw new Exception("Real pointer did not restore controls: foreground="+window.ApplicationForeground()+" pointer="+Cursor.Position+" last="+window.lastPointer+" enabled="+window.Enabled+" idle="+window.chromeHidden);NativePointer.TestButton(true);WaitUi(100);NativePointer.TestButton(false);WaitUi(220);if(window.engine.State!=4)throw new Exception("Native video click did not pause");NativePointer.TestButton(true);WaitUi(100);NativePointer.TestButton(false);WaitUi(220);if(window.engine.State!=3)throw new Exception("Native video click did not resume");window.SelectRemoteControl(window.pauseButton);window.SendRemoteTestCommand(10);if(window.remoteButton==window.pauseButton)throw new Exception("Remote player navigation did not move");window.SelectRemoteControl(window.pauseButton);window.SendRemoteTestCommand(14);WaitUi(250);if(window.engine.State!=4)throw new Exception("Remote player confirmation did not pause");window.SendRemoteTestCommand(14);WaitUi(250);if(window.engine.State!=3)throw new Exception("Remote player confirmation did not resume");window.SendRemoteTestCommand(16);var initialVolume=window.volume.Value;window.SendRemoteTestCommand(9);if(window.remoteMode!=RemoteMode.Player||window.volume.Value!=Math.Max(0,initialVolume-5))throw new Exception("Remote playback volume down failed");window.SendRemoteTestCommand(10);if(window.volume.Value!=initialVolume)throw new Exception("Remote playback volume up failed");window.SendRemoteTestCommand(14);WaitUi(250);if(window.engine.State!=4)throw new Exception("Direct remote pause failed");window.SendRemoteTestCommand(14);WaitUi(250);if(window.engine.State!=3)throw new Exception("Direct remote resume failed");window.SendRemoteTestCommand(31);if(window.remoteMode!=RemoteMode.Mouse||window.HandleRemote(RemoteDirection.Up))throw new Exception("Remote mouse mode failed");window.SendRemoteTestCommand(13);if(window.remoteMode!=RemoteMode.Tv)throw new Exception("Remote TV mode failed");window.ExitFullscreen();window.WindowState=FormWindowState.Maximized;WaitUi(100);TestTrace("pointer pause/resume passed; checking same-window fullscreen return");var mainHandle=window.Handle;var previousState=window.WindowState;window.ToggleFullscreen();window.ReturnFromPlayer();if(!window.cinemaFullscreen)throw new Exception("Fullscreen lost during navigation");window.ExitFullscreen();WaitUi(120);TestTrace("return: old HWND="+mainHandle+" current="+window.Handle+" state="+window.WindowState+" expected="+previousState+" visible="+window.Visible+" catalog="+window.catalog.Visible);if(window.cinemaFullscreen||!window.Visible||window.WindowState!=previousState||!window.catalog.Visible)throw new Exception("Player return changed or minimized main window");TestTrace("same-window return passed; checking live autoplay");window.kind="live";window.guideMode=false;window.entries=new List<Entry>{new Entry(){Id="local-live",Name="Canal local de teste",Url=new Uri(path).AbsoluteUri}};window.category.Items.Clear();window.category.Items.Add(new Entry(){Id="",Name="Todos"});window.category.SelectedIndex=0;window.Filter();window.vlc=executable;Cursor.Position=window.items.PointToScreen(new Point(50,50));NativePointer.TestButton(true);WaitUi(90);NativePointer.TestButton(false);WaitUi(450);for(int i=0;i<30&&window.engine.State!=3;i++)WaitUi(100);TestTrace("live: state="+window.engine.State+" page="+window.playbackScreen.Visible+" selected="+(window.items.SelectedItem!=null)+" current="+(window.currentMedia==null?"none":window.currentMedia.Id));if(!window.playbackScreen.Visible||window.engine.State!=3||window.currentMedia==null||window.currentMedia.Id!="local-live")throw new Exception("Single click live autoplay failed");window.ReturnFromPlayer();if(!window.catalog.Visible||window.WindowState!=previousState)throw new Exception("Live return failed");window.Close();
 }}finally{NativePointer.TestButton(false);if(File.Exists(path))File.Delete(path);}}
 static void TestTrace(string value){if(Environment.GetCommandLineArgs().Any(x=>x=="--smoke-test"||x=="--input-test"))File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-trace.txt"),value+Environment.NewLine);}
 void CinemaLayoutTest(){InputRegressionTest();TestTrace("cinema layout");if(seek.Width<200)throw new Exception("Timeline width invalid");var sample=new Entry(){Name="Filme de demonstração (2026)",Details=new MediaDetails(){Plot="Descrição do conteúdo fornecida pelo catálogo. Elenco, gênero, classificação e data aparecem antes de reproduzir.",Rating="7",Genre="Drama",Date="2026-11-02",Cast="Elenco de demonstração",Director="Direção de demonstração"}};HidePages();detailsScreen.Visible=true;detailsScreen.BringToFront();detailEntry=sample;detailsCover.Image=logoImage;RenderDetails(sample);AttachHome(detailsScreen);Snapshot("synopsis");if(detailsBack.Top<=detailsPlay.Top||detailsCover.Width<150)throw new Exception("Synopsis controls invalid");ShowPlayback();playingMetadata.Text=sample.Name+Environment.NewLine+sample.Details.Summary;RefreshOverlays();if(!overlay.Visible)throw new Exception("Overlay missing");using(var bitmap=new Bitmap(overlay.Width,overlay.Height)){overlay.DrawToBitmap(bitmap,new Rectangle(0,0,bitmap.Width,bitmap.Height));bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ui-previews","controls.png"));}TestTrace("fullscreen");var monitor=CurrentMonitorBounds();var original=Bounds;var originalBorder=FormBorderStyle;var originalTopMost=TopMost;ToggleFullscreen();PerformLayout();if(!cinemaFullscreen||FormBorderStyle!=FormBorderStyle.None||!TopMost||videoSurface.RectangleToScreen(videoSurface.ClientRectangle)!=monitor)throw new Exception("Fullscreen video does not cover the monitor");RefreshOverlays();if(!overlay.Visible||!fullscreenButton.Visible||!monitorButton.Visible)throw new Exception("Fullscreen controls missing");lastActivity=DateTime.UtcNow.AddSeconds(-5);Cursor.Position=new Point(monitor.Left+monitor.Width/2,monitor.Top+monitor.Height/2);RefreshOverlays();if(overlay.Visible)throw new Exception("Fullscreen controls did not hide");var destination=new Rectangle(-1280,0,1280,680);if(!destination.Contains(MoveWindowBounds(new Rectangle(900,600,1000,740),new Rectangle(0,0,1920,1040),destination)))throw new Exception("Monitor transfer geometry invalid");ExitFullscreen();if(Bounds!=original||FormBorderStyle!=originalBorder||TopMost!=originalTopMost)throw new Exception("Original window was not restored");ReturnFromPlayer();if(!detailsScreen.Visible||WindowState==FormWindowState.Minimized)throw new Exception("Synopsis back navigation failed");ToggleFullscreen();ShowHome();if(!cinemaFullscreen||FormBorderStyle!=FormBorderStyle.None)throw new Exception("App fullscreen lost on home navigation");ExitFullscreen();detailsEpoch++;}
}


internal static class NativePointer {
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [System.Runtime.InteropServices.DllImport("kernel32.dll")]static extern uint GetCurrentProcessId();
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point point);
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool IsChild(IntPtr parent,IntPtr child);
 public static bool OwnProcessForeground(){uint pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);return pid==GetCurrentProcessId();}
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
 public static void TestButton(bool down){mouse_event(down?2u:4u,0,0,0,UIntPtr.Zero);}
 public static short ButtonState(){return GetAsyncKeyState(1);}
 public static IntPtr WindowAt(Point point){return WindowFromPoint(point);}
 public static bool Child(IntPtr parent,IntPtr child){return IsChild(parent,child);}
}


