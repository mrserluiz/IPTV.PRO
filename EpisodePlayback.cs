using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Globalization;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

// All marker times use milliseconds. Unknown markers remain -1; never infer
// credits from a fixed number of seconds before the end of an episode.
public sealed class EpisodeMarkers {
 public long IntroStart = -1, IntroEnd = -1, CreditsStart = -1;
 public EpisodeMarkers Copy() { return (EpisodeMarkers)MemberwiseClone(); }
 public bool HasIntro(long length) { return IntroStart >= 0 && IntroEnd > IntroStart && IntroEnd < length; }
 public bool HasCredits(long length) { return CreditsStart > 0 && CreditsStart < length; }
}

public partial class XCIPTVPC {
 List<Entry> episodeQueue = new List<Entry>();
 EpisodeMarkers episodeMarkers = new EpisodeMarkers();
 Button nextEpisodeButton, cancelEpisodeButton, skipIntroButton;
 FloatingPanel introPrompt, nextEpisodePrompt;
 Panel episodeNoticeRow;
 bool showIntroPrompt, showNextEpisodePrompt;
 sealed class PromptMotion {public bool Placed;public Rectangle From,Target;public DateTime Started;}
 PromptMotion introPromptMotion=new PromptMotion(), nextPromptMotion=new PromptMotion();
 Label episodeNotice;
 bool autoEpisodes = true, autoCredits = true;
 bool episodePlaying, episodeAdvancing, episodeCancelled;
 int episodeGeneration, chapterAttempts;
 double episodeCountdown = -1;
 DateTime episodeTick, nextChapterCheck;
 Dictionary<string,object> savedIntros = new Dictionary<string,object>();
 Dictionary<string,object> savedCredits = new Dictionary<string,object>();

 static int EpisodeNumber(string value) {
  int number;
  return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number) && number >= 0 ? number : int.MaxValue;
 }

 static long MarkerSeconds(object value) {
  if (value == null || value is bool) return -1;
  string text = Convert.ToString(value, CultureInfo.InvariantCulture);
  double seconds;
  if (text.IndexOf(':') >= 0) {
   if (text.Count(c=>c==':')==1) text="00:"+text;
   TimeSpan time;
   if (!TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out time)) return -1;
   seconds = time.TotalSeconds;
  } else if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)) return -1;
  return double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0 || seconds > 86400 ? -1 : (long)(seconds * 1000);
 }

 static EpisodeMarkers ReadEpisodeMarkers(Dictionary<string,object> data) {
  var markers = new EpisodeMarkers();
  object raw;
  if (data.TryGetValue("intro_start", out raw)) markers.IntroStart = MarkerSeconds(raw);
  if (data.TryGetValue("intro_end", out raw)) markers.IntroEnd = MarkerSeconds(raw);
  if (data.TryGetValue("credits_start", out raw)) markers.CreditsStart = MarkerSeconds(raw);
  if (data.TryGetValue("intro", out raw)) {
   var intro = Dict(raw);
   if (intro.TryGetValue("start", out raw)) markers.IntroStart = MarkerSeconds(raw);
   if (intro.TryGetValue("end", out raw)) markers.IntroEnd = MarkerSeconds(raw);
  }
  return markers;
 }

 static List<Entry> ParseEpisodes(object raw, Entry series) {
  var list = new List<Entry>();
  foreach (var season in Dict(raw)) foreach (var value in Rows(season.Value)) {
   var data = Dict(value);
   if (string.IsNullOrWhiteSpace(Get(data,"id"))) continue;
   object info;
   var markers = ReadEpisodeMarkers(data);
   if (data.TryGetValue("info", out info)) {
    var extra = ReadEpisodeMarkers(Dict(info));
    if (extra.IntroStart >= 0) markers.IntroStart = extra.IntroStart;
    if (extra.IntroEnd >= 0) markers.IntroEnd = extra.IntroEnd;
    if (extra.CreditsStart >= 0) markers.CreditsStart = extra.CreditsStart;
   }
   list.Add(new Entry {
    Name="T"+season.Key+" · "+Get(data,"episode_num")+" · "+Get(data,"title"),
    Id=Get(data,"id"), Extension=Get(data,"container_extension","mp4"),
    Icon=series.Icon, Details=series.Details, FavoriteTarget=series,
    SeasonNumber=EpisodeNumber(season.Key), EpisodeNumber=EpisodeNumber(Get(data,"episode_num")), Markers=markers
   });
  }
  // Stable sorting also preserves provider order when an episode has no number.
  return list.OrderBy(e=>e.SeasonNumber).ThenBy(e=>e.EpisodeNumber).GroupBy(e=>e.Id).Select(g=>g.First()).ToList();
 }

 void BuildEpisodeControls() {
  introPrompt=new FloatingPanel {MediaCommand=ForwardPlayerMediaCommand,Padding=new Padding(2)};
  nextEpisodePrompt=new FloatingPanel {MediaCommand=ForwardPlayerMediaCommand,Padding=new Padding(2)};
  skipIntroButton=PlayerButton("Pular intro ▶",240);
  skipIntroButton.Dock=DockStyle.Fill;
  skipIntroButton.Click+=(s,e)=>SkipIntro();
  introPrompt.Controls.Add(skipIntroButton);
  nextEpisodeButton=PlayerButton("Próximo episódio ▶",240);
  nextEpisodeButton.Dock=DockStyle.Bottom;
  nextEpisodeButton.Height=34;
  nextEpisodeButton.Click+=async(s,e)=>await AdvanceEpisode();
  episodeNoticeRow=new Panel {Dock=DockStyle.Fill};
  episodeNotice=new Label {Dock=DockStyle.Fill,ForeColor=Color.FromArgb(94,195,242),TextAlign=ContentAlignment.MiddleCenter,AutoEllipsis=true};
  cancelEpisodeButton=PlayerButton("×",28);
  cancelEpisodeButton.Dock=DockStyle.Right;
  cancelEpisodeButton.AccessibleName="Cancelar passagem automática neste episódio";
  buttonHints.SetToolTip(cancelEpisodeButton,cancelEpisodeButton.AccessibleName);
  cancelEpisodeButton.Click+=(s,e)=>{episodeCancelled=true;episodeCountdown=-1;UpdateEpisodeControls();};
  episodeNoticeRow.Controls.Add(episodeNotice);episodeNoticeRow.Controls.Add(cancelEpisodeButton);episodeNotice.BringToFront();
  nextEpisodePrompt.Controls.Add(episodeNoticeRow);nextEpisodePrompt.Controls.Add(nextEpisodeButton);episodeNoticeRow.BringToFront();
  foreach(var button in new[]{skipIntroButton,nextEpisodeButton}) {
   button.Font=new Font("Segoe UI",10.5f,FontStyle.Bold);
   button.Margin=Padding.Empty;
  }
  foreach(var button in new[]{skipIntroButton,nextEpisodeButton,cancelEpisodeButton}) {
   button.MouseDown+=(s,e)=>SuppressEpisodePointer();
   button.Click+=(s,e)=>SuppressEpisodePointer();
  }
  episodeNotice.Font=new Font("Segoe UI",9,FontStyle.Bold);
  LoadEpisodePreferences();UpdateEpisodeControls();
 }

 void SuppressEpisodePointer() {
  // A disappearing prompt exposes VLC beneath the mouse on the same release.
  // Do not interpret that release as an extra click on the video.
  videoInputReadyAt=DateTime.UtcNow.AddMilliseconds(350);videoMouseDown=false;
 }

 bool PointerOverEpisodePrompt(Point point) {
  foreach(var prompt in new[]{introPrompt,nextEpisodePrompt}) {
   if(prompt==null || !prompt.Visible || !prompt.Bounds.Contains(point))continue;
   IntPtr hit=NativePointer.WindowAt(point);
   if(hit==prompt.Handle || NativePointer.Child(prompt.Handle,hit))return true;
  }
  return false;
 }

 void HideEpisodePrompt(FloatingPanel prompt,PromptMotion motion) {
  motion.Placed=false;
  if(prompt==null || !prompt.Visible)return;
  if(remoteRegion!=null && prompt.Contains(remoteRegion))SelectRemoteControl(null);
  bool restoreFocus=prompt.ContainsFocus && ApplicationForeground();
  prompt.Hide();
  if(restoreFocus && Visible && Enabled && !closingCinema)Activate();
 }

 void HideEpisodePrompts() {
  HideEpisodePrompt(introPrompt,introPromptMotion);
  HideEpisodePrompt(nextEpisodePrompt,nextPromptMotion);
 }

 void PlaceEpisodePrompt(FloatingPanel prompt,PromptMotion motion,Rectangle video,bool menuVisible,int height) {
  int width=Math.Max(250,Math.Min(320,(int)(video.Width*.23)));
  // Reserve the full countdown text, including its final digit, at any DPI.
  if(prompt==nextEpisodePrompt && episodeCountdown>=0)
   width=Math.Max(width,TextRenderer.MeasureText(episodeNotice.Text,episodeNotice.Font).Width+cancelEpisodeButton.Width+16);
  width=Math.Min(width,Math.Max(200,video.Width-32));
  int right=video.Right-18;
  int bottom=menuVisible ? overlay.Top-10 : video.Bottom-18;
  var target=new Rectangle(Math.Max(video.Left+8,right-width),Math.Max(video.Top+12,bottom-height),width,height);
  bool raise=prompt.Visible && motion.Target!=target;
  if(!motion.Placed || !prompt.Visible || motion.Target.X!=target.X || motion.Target.Width!=width || motion.Target.Height!=height) {
   motion.Placed=true;motion.From=motion.Target=target;motion.Started=DateTime.UtcNow;
   prompt.Bounds=target;
  } else {
   if(motion.Target!=target){motion.From=prompt.Bounds;motion.Target=target;motion.Started=DateTime.UtcNow;}
   double progress=Math.Max(0,Math.Min(1,(DateTime.UtcNow-motion.Started).TotalMilliseconds/180));
   double smooth=progress*progress*(3-2*progress);
   int y=motion.From.Y+(int)Math.Round((target.Y-motion.From.Y)*smooth);
   var bounds=new Rectangle(target.X,y,width,height);
   if(prompt.Bounds!=bounds)prompt.Bounds=bounds;
  }
  ShowPlayerOverlay(prompt);
  if(raise)SetWindowPos(prompt.Handle,new IntPtr(TopMost?-1:-2),0,0,0,0,0x0213);
 }

 void RefreshEpisodePrompts(Rectangle video,bool menuVisible) {
  if(showIntroPrompt)PlaceEpisodePrompt(introPrompt,introPromptMotion,video,menuVisible,38);
  else HideEpisodePrompt(introPrompt,introPromptMotion);
  if(showNextEpisodePrompt)PlaceEpisodePrompt(nextEpisodePrompt,nextPromptMotion,video,menuVisible,episodeCountdown>=0?64:38);
  else HideEpisodePrompt(nextEpisodePrompt,nextPromptMotion);
 }

 void SkipIntro() {
  if (engine==null || !engine.Seekable || recorder!=null || !episodeMarkers.HasIntro(engine.Length)) return;
  long time=engine.Time;
  if (time<episodeMarkers.IntroStart || time>=episodeMarkers.IntroEnd) return;
  engine.Position=(float)episodeMarkers.IntroEnd/engine.Length;
  showIntroPrompt=false;skipIntroButton.Visible=false;
  HideEpisodePrompt(introPrompt,introPromptMotion);
 }

 Entry NextEpisode() {
  int index = episodeQueue.IndexOf(currentMedia);
  return index >= 0 && index+1 < episodeQueue.Count ? episodeQueue[index+1] : null;
 }

 void BeginEpisode(Entry entry) {
  episodeGeneration++;
  episodeQueue = kind=="series" && episodes && entry.FavoriteTarget!=null && entries.Contains(entry)
   ? new List<Entry>(entries) : new List<Entry>();
  episodeMarkers=(entry.Markers??new EpisodeMarkers()).Copy();
  episodePlaying=episodeCancelled=false;
  chapterAttempts=0; nextChapterCheck=DateTime.UtcNow;
  episodeCountdown=-1; episodeTick=DateTime.UtcNow;
  if (episodeQueue.Count>0) {
   object raw;
   if (savedIntros.TryGetValue(SeriesPlaybackKey(),out raw)) {
    var configured=ReadEpisodeMarkers(Dict(raw));
    episodeMarkers.IntroStart=configured.IntroStart; episodeMarkers.IntroEnd=configured.IntroEnd;
   }
   if (savedCredits.TryGetValue(SeriesPlaybackKey()+":"+entry.Id,out raw)) episodeMarkers.CreditsStart=MarkerSeconds(raw);
  }
  UpdateEpisodeControls();
 }

 void CancelEpisodePlayback() {
  episodeGeneration++; episodeQueue.Clear(); episodeCountdown=-1;
  episodePlaying=false; UpdateEpisodeControls();
 }

 static void MergeChapterMarkers(EpisodeMarkers markers, IList<EmbeddedVlc.Chapter> chapters, long length) {
  // Only explicitly named chapters qualify, never "Chapter 1" or a dark frame.
  for (int i=0;i<chapters.Count;i++) {
   var chapter=chapters[i];
   string name=(chapter.Name??"").Trim().ToLowerInvariant();
   long end=chapter.Duration>0 ? chapter.Start+chapter.Duration : i+1<chapters.Count ? chapters[i+1].Start : -1;
   if (markers.IntroEnd<0 && (name=="intro" || name=="opening" || name=="opening credits" || name=="abertura") && chapter.Start>=0 && end>chapter.Start && end<length) {
    markers.IntroStart=chapter.Start; markers.IntroEnd=end;
   }
   if (markers.CreditsStart<0 && (name=="credits" || name=="end credits" || name=="ending credits" || name=="créditos" || name=="créditos finais") && chapter.Start>0 && chapter.Start<length)
    markers.CreditsStart=chapter.Start;
  }
 }

 async void UpdateEpisodePlayback(int state) {
  DateTime now=DateTime.UtcNow;
  double elapsed=Math.Max(0,Math.Min(1,(now-episodeTick).TotalSeconds)); episodeTick=now;
  if (episodeQueue.Count==0 || episodeAdvancing || closingCinema || !playbackScreen.Visible || engine==null) return;
  if (state==3) episodePlaying=true;
  if (state==7 || state==5) { episodeCountdown=-1; UpdateEpisodeControls(); return; }
  if (recordDialog || recorder!=null || seeking || !Enabled || busy || (state!=3 && state!=6)) {UpdateEpisodeControls();return;}
  long length=engine.Length, time=engine.Time;
  if (state==3 && chapterAttempts<8 && now>=nextChapterCheck && length>0) {
   nextChapterCheck=now.AddSeconds(2); chapterAttempts++;
   try { MergeChapterMarkers(episodeMarkers,engine.Chapters(),length); } catch (EntryPointNotFoundException) { chapterAttempts=8; }
  }
  bool trigger=autoEpisodes && !episodeCancelled && episodePlaying && NextEpisode()!=null &&
   (state==6 || (state==3 && autoCredits && episodeMarkers.HasCredits(length) && time>=episodeMarkers.CreditsStart));
  if (!trigger) { episodeCountdown=-1; UpdateEpisodeControls(); return; }
  if (episodeCountdown<0) episodeCountdown=5;
  else episodeCountdown-=elapsed;
  UpdateEpisodeControls();
  if (episodeCountdown<=0) await AdvanceEpisode();
 }

 async Task AdvanceEpisode() {
  Entry next=NextEpisode();
  if (next==null || episodeAdvancing || closingCinema || !playbackScreen.Visible || recorder!=null || recordDialog) return;
  episodeAdvancing=true;
  int generation=episodeGeneration;
  try {
   detailEntry=next;
   await StartMedia(next);
   if (generation==episodeGeneration) episodeCancelled=true;
  } catch {
   episodeCancelled=true;
   status.Text="Não foi possível iniciar o próximo episódio. Tente novamente.";
  } finally { episodeAdvancing=false; UpdateEpisodeControls(); }
 }

 void UpdateEpisodeControls() {
  if(introPrompt==null)return;
  bool active=episodeQueue.Count>0 && episodePlaying && !episodeAdvancing && engine!=null && playbackScreen!=null && playbackScreen.Visible && recorder==null;
  int state=engine==null?0:engine.State;
  bool available=active && (state==3 || state==4 || state==6);
  long time=engine==null?0:engine.Time,length=engine==null?0:engine.Length;
  bool credits=state==6 || (episodeMarkers.HasCredits(length) && time>=episodeMarkers.CreditsStart);
  showIntroPrompt=available && !credits && engine.Seekable && episodeMarkers.HasIntro(length) && time>=episodeMarkers.IntroStart && time<episodeMarkers.IntroEnd;
  showNextEpisodePrompt=available && credits && NextEpisode()!=null;
  skipIntroButton.Visible=showIntroPrompt;
  nextEpisodeButton.Visible=showNextEpisodePrompt;
  nextEpisodeButton.Enabled=!episodeAdvancing;
  bool countdown=showNextEpisodePrompt && episodeCountdown>=0;
  episodeNoticeRow.Visible=cancelEpisodeButton.Visible=countdown;
  episodeNotice.Text=countdown ? "REPRODUÇÃO AUTOMÁTICA EM "+Math.Max(1,(int)Math.Ceiling(episodeCountdown)) : "";
  if(!showIntroPrompt)HideEpisodePrompt(introPrompt,introPromptMotion);
  if(!showNextEpisodePrompt)HideEpisodePrompt(nextEpisodePrompt,nextPromptMotion);
 }

 string SeriesPlaybackKey() {
  var series=currentMedia==null ? null : currentMedia.FavoriteTarget;
  string identity=(host??"")+"\n"+(username??"")+"\n"+(series==null ? "" : series.Id);
  using (var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-","");
 }

 void LoadEpisodePreferences() {
  try {
   string path=Path.Combine(dataDir,"series-playback.json");
   if (!File.Exists(path)) return;
   var saved=Dict(new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)));
   autoEpisodes=Get(saved,"autoplay","True").Equals("True",StringComparison.OrdinalIgnoreCase);
   autoCredits=Get(saved,"skipCredits","True").Equals("True",StringComparison.OrdinalIgnoreCase);
   object raw;
   if (saved.TryGetValue("intros",out raw)) savedIntros=Dict(raw);
   if (saved.TryGetValue("credits",out raw)) savedCredits=Dict(raw);
  } catch { status.Text="Não foi possível carregar os ajustes de episódios."; }
 }

 void SaveEpisodePreferences() {
  try {
   Directory.CreateDirectory(dataDir);
   string path=Path.Combine(dataDir,"series-playback.json"), temporary=path+".tmp";
   var saved=new Dictionary<string,object>{{"autoplay",autoEpisodes},{"skipCredits",autoCredits},{"intros",savedIntros},{"credits",savedCredits}};
   File.WriteAllText(temporary,new JavaScriptSerializer().Serialize(saved));
   if (File.Exists(path)) File.Replace(temporary,path,null); else File.Move(temporary,path);
  } catch { MessageBox.Show(this,"Os ajustes valem nesta sessão, mas não foi possível salvá-los.","Episódios"); }
 }

 void ShowEpisodeOptions() {
  if (episodeQueue.Count==0 || engine==null) return;
  recordDialog=true;
  try {
   using (var dialog=new Form { Text="Série / abertura e créditos",ClientSize=new Size(540,415),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false }) {
    var autoplay=new CheckBox { Text="Reproduzir próximo episódio automaticamente",Checked=autoEpisodes,AutoSize=true,Location=new Point(20,20) };
    var intros=new Label { Text="O botão Pular intro aparece durante a abertura marcada.",AutoSize=true,Location=new Point(20,52) };
    var credits=new CheckBox { Text="Ir ao próximo nos créditos (contagem de 5 segundos)",Checked=autoCredits,AutoSize=true,Location=new Point(20,84) };
    var note=new Label { Text="Usa marcações do catálogo ou capítulos nomeados do vídeo.\nSem marcações, só avança quando o episódio termina.\nAjuste opcional em segundos; 0 no fim desativa a marcação manual.",Location=new Point(20,118),Size=new Size(500,65) };
    var introLabel=new Label { Text="Abertura desta série: início / fim",Location=new Point(20,194),AutoSize=true };
    var start=new NumericUpDown { Minimum=0,Maximum=86400,Value=Math.Min(86400,Math.Max(0,episodeMarkers.IntroStart/1000)),Location=new Point(325,190),Width=85 };
    var end=new NumericUpDown { Minimum=0,Maximum=86400,Value=Math.Min(86400,Math.Max(0,episodeMarkers.IntroEnd/1000)),Location=new Point(425,190),Width=85 };
    var warning=new Label { Text="A abertura manual vale para a série inteira. Ela pode variar entre episódios.",Location=new Point(20,225),Size=new Size(500,36) };
    var creditsLabel=new Label { Text="Créditos só deste episódio: início",Location=new Point(20,270),AutoSize=true };
    var creditTime=new NumericUpDown { Minimum=0,Maximum=86400,Value=Math.Min(86400,Math.Max(0,episodeMarkers.CreditsStart/1000)),Location=new Point(325,266),Width=85 };
    var mark=new Button { Text="Usar posição atual",Location=new Point(325,300),Size=new Size(185,30) };
    mark.Click+=(s,e)=>creditTime.Value=Math.Min(86400,Math.Max(0,engine.Time/1000));
    var save=new Button { Text="Salvar",DialogResult=DialogResult.OK,Location=new Point(325,365),Size=new Size(85,30) };
    var cancel=new Button { Text="Cancelar",DialogResult=DialogResult.Cancel,Location=new Point(425,365),Size=new Size(85,30) };
    dialog.Controls.AddRange(new Control[]{autoplay,intros,credits,note,introLabel,start,end,warning,creditsLabel,creditTime,mark,save,cancel});dialog.AcceptButton=save;dialog.CancelButton=cancel;
    if (dialog.ShowDialog(this)!=DialogResult.OK) return;
    autoEpisodes=autoplay.Checked;autoCredits=credits.Checked;
    // Do not save detected markers as series-wide defaults without editing them.
    if ((long)start.Value!=Math.Max(0,episodeMarkers.IntroStart/1000) || (long)end.Value!=Math.Max(0,episodeMarkers.IntroEnd/1000)) {
     if (end.Value>start.Value) {
      savedIntros[SeriesPlaybackKey()]=new Dictionary<string,object>{{"intro_start",start.Value},{"intro_end",end.Value}};
      episodeMarkers.IntroStart=(long)start.Value*1000;episodeMarkers.IntroEnd=(long)end.Value*1000;
     } else { savedIntros.Remove(SeriesPlaybackKey());episodeMarkers.IntroStart=episodeMarkers.IntroEnd=-1; }
    }
    if ((long)creditTime.Value!=Math.Max(0,episodeMarkers.CreditsStart/1000)) {
     if (creditTime.Value>0) savedCredits[SeriesPlaybackKey()+":"+currentMedia.Id]=creditTime.Value;
     else savedCredits.Remove(SeriesPlaybackKey()+":"+currentMedia.Id);
     episodeMarkers.CreditsStart=creditTime.Value>0 ? (long)creditTime.Value*1000 : -1;
    }
    episodeCountdown=-1; SaveEpisodePreferences();
   }
  } finally { recordDialog=false;episodeTick=lastActivity=DateTime.UtcNow;UpdateEpisodeControls(); }
 }

 static void EpisodeDataTest() {
  var series=new Entry {Id="synthetic-series",Name="Série de teste"};
  object response=new JavaScriptSerializer().DeserializeObject("{\"10\":[{\"id\":\"c\",\"episode_num\":1}],\"2\":[{\"id\":\"b\",\"episode_num\":10},{\"id\":\"a\",\"episode_num\":2,\"info\":{\"intro_start\":\"00:10\",\"intro_end\":\"01:30\",\"credits_start\":\"00:40:00\"}}]}");
  var episodes=ParseEpisodes(response,series);
  if (string.Join(",",episodes.Select(e=>e.Id))!="a,b,c" || episodes[0].FavoriteTarget!=series)
   throw new Exception("Numeric episode/season ordering failed");
  var markers=episodes[0].Markers;
  if (markers.IntroStart!=10000 || markers.IntroEnd!=90000 || markers.CreditsStart!=2400000)
   throw new Exception("Provider timestamp conversion failed");
  foreach(var value in new object[]{null,true,"NaN","Infinity",-1,"bad","25:00:00"})
   if (MarkerSeconds(value)!=-1) throw new Exception("Invalid episode marker accepted");
  var unknown=new EpisodeMarkers();
  MergeChapterMarkers(unknown,new List<EmbeddedVlc.Chapter>{new EmbeddedVlc.Chapter {Name="Chapter 1",Start=0,Duration=1000}},5000);
  if (unknown.HasIntro(5000) || unknown.HasCredits(5000)) throw new Exception("Generic chapter treated as opening/credits");
  MergeChapterMarkers(unknown,new List<EmbeddedVlc.Chapter>{new EmbeddedVlc.Chapter {Name="Abertura",Start=100,Duration=1000},new EmbeddedVlc.Chapter {Name="Créditos finais",Start=4000,Duration=1000}},5000);
  if (unknown.IntroEnd!=1100 || unknown.CreditsStart!=4000 || unknown.HasIntro(1000)) throw new Exception("Named chapter markers or duration validation failed");
 }

 static void EpisodeWait(Func<bool> condition,int timeout,string failure) {
  DateTime until=DateTime.UtcNow.AddMilliseconds(timeout);
  while (!condition() && DateTime.UtcNow<until) WaitUi(50);
  if (!condition()) throw new Exception(failure);
 }

 void SnapshotEpisodePrompts(string name) {
  Rectangle video=videoSurface.RectangleToScreen(videoSurface.ClientRectangle);
  string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ui-previews");Directory.CreateDirectory(folder);
  using(var bitmap=new Bitmap(video.Width,video.Height))using(var graphics=Graphics.FromImage(bitmap)) {
   graphics.Clear(Color.FromArgb(19,30,40));
   foreach(var panel in new[]{overlay,playerBack,introPrompt,nextEpisodePrompt}) {
    if(!panel.Visible)continue;
    using(var layer=new Bitmap(panel.Width,panel.Height)) {
     panel.DrawToBitmap(layer,new Rectangle(Point.Empty,layer.Size));
     graphics.DrawImageUnscaled(layer,panel.Left-video.Left,panel.Top-video.Top);
    }
   }
   bitmap.Save(Path.Combine(folder,name+".png"));
  }
 }

 static void EpisodeVideoClick() {
  NativePointer.TestButton(true);WaitUi(90);NativePointer.TestButton(false);WaitUi(240);
 }

 public static void EpisodePlaybackTest(string executable) {
  EpisodeDataTest();
  string folder=Path.Combine(Path.GetTempPath(),"XCIPTV-episode-test-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  string path=Path.Combine(folder,"synthetic.avi");
  try {
   EmbeddedVlc.WriteVideo(path,400);
   using(var window=new XCIPTVPC()) {
    window.dataDir=folder;window.savedIntros.Clear();window.savedCredits.Clear();
    window.autoEpisodes=window.autoCredits=true;
    window.Show();window.Activate();window.kind="series";window.episodes=true;window.vlc=executable;
    var series=new Entry {Id="local-series",Name="Série local"};
    var first=new Entry {Id="1",Name="T1 E1",Url=new Uri(path).AbsoluteUri,FavoriteTarget=series,Markers=new EpisodeMarkers {IntroStart=2000,IntroEnd=15000,CreditsStart=30000}};
    var second=new Entry {Id="2",Name="T1 E2",Url=first.Url,FavoriteTarget=series};
    var third=new Entry {Id="3",Name="T2 E1",Url=first.Url,FavoriteTarget=series};
    window.entries=new List<Entry>{first,second,third};window.engine=new EmbeddedVlc(executable,true);
    var start=window.StartMedia(first);
    EpisodeWait(()=>start.IsCompleted && window.engine.State==3 && window.engine.Length>0 && window.engine.Time>=2400,10000,"Episode did not start");start.GetAwaiter().GetResult();
    window.UpdateEpisodePlayback(3);window.Activate();window.RefreshOverlays();WaitUi(100);
    if(!window.skipIntroButton.Visible || window.nextEpisodePrompt.Visible || window.overlay.Contains(window.skipIntroButton))
     throw new Exception("Intro prompt is missing, inside the player menu or accompanied by a premature next button");
    var normalVideo=window.videoSurface.RectangleToScreen(window.videoSurface.ClientRectangle);
    var normalPoint=new Point(normalVideo.Left+normalVideo.Width/2,normalVideo.Top+normalVideo.Height/3);
    Cursor.Position=normalPoint;window.lastPointer=normalPoint;window.lastActivity=DateTime.UtcNow.AddSeconds(-5);window.RefreshOverlays();WaitUi(240);
    if(window.overlay.Visible || !window.introPrompt.Visible)throw new Exception("Windowed player cannot show the intro prompt without its controls");
    window.ToggleFullscreen();
    var video=window.videoSurface.RectangleToScreen(window.videoSurface.ClientRectangle);
    var point=new Point(video.Left+video.Width/2,video.Top+video.Height/3);
    Cursor.Position=point;window.lastPointer=point;window.lastActivity=DateTime.UtcNow.AddSeconds(-5);window.RefreshOverlays();WaitUi(240);
    if(window.overlay.Visible || !window.introPrompt.Visible || window.introPrompt.Bottom<video.Bottom-30)
     throw new Exception("Independent intro prompt did not remain at the bottom with the menu hidden");
    if(window.introPrompt.Owner!=window || !window.introPrompt.TopMost)throw new Exception("Fullscreen intro prompt is not owned or above the video");
    window.SnapshotEpisodePrompts("episode-intro-alone");
    Cursor.Position=window.skipIntroButton.PointToScreen(new Point(window.skipIntroButton.Width/2,window.skipIntroButton.Height/2));WaitUi(120);
    if(window.overlay.Visible || !window.PointerOverEpisodePrompt(Cursor.Position))throw new Exception("Hovering intro prompt opened player controls");
    EpisodeVideoClick();
    EpisodeWait(()=>window.engine.Time>=14900,3000,"Native intro prompt click did not seek");
    if(window.engine.State!=3 || window.overlay.Visible)throw new Exception("Intro prompt click paused video or opened the player menu");
    window.engine.Position=.1f;
    EpisodeWait(()=>window.engine.Time>=3900 && window.engine.Time<12000 && window.introPrompt.Visible,3000,"Intro rewind did not restore the independent prompt");
    Cursor.Position=point;window.lastPointer=point;window.lastActivity=DateTime.UtcNow.AddSeconds(-5);window.RefreshOverlays();WaitUi(220);
    int low=window.introPrompt.Top;
    EpisodeVideoClick();
    EpisodeWait(()=>window.overlay.Visible && window.introPrompt.Bottom<=window.overlay.Top-8,1500,"Showing the player menu did not raise the intro prompt above it");
    if(window.introPrompt.Top>=low || window.engine.State!=3)throw new Exception("Revealing controls paused the video or did not move the prompt");
    window.SnapshotEpisodePrompts("episode-intro-with-menu");
    if(!window.RemoteButtons(window.introPrompt).Contains(window.skipIntroButton))throw new Exception("Floating intro is absent from remote navigation");
    window.SelectRemoteControl(window.skipIntroButton);window.SendRemoteTestCommand(14);
    EpisodeWait(()=>window.engine.Time>=14900 && !window.introPrompt.Visible,3000,"Remote intro confirmation did not skip");
    if(window.nextEpisodePrompt.Visible)throw new Exception("Next episode appeared before final credits");
    window.engine.Position=.8f;
    EpisodeWait(()=>window.episodeCountdown>=0 && window.nextEpisodePrompt.Visible,4000,"Credits countdown prompt missing");
    window.lastActivity=DateTime.UtcNow.AddSeconds(-5);window.RefreshOverlays();WaitUi(240);
    if(window.overlay.Visible || !window.nextEpisodePrompt.Visible || !window.cancelEpisodeButton.Visible || window.episodeCountdown>5)
     throw new Exception("Five-second credits prompt depends on the player menu");
    if(TextRenderer.MeasureText(window.episodeNotice.Text,window.episodeNotice.Font).Width>window.episodeNotice.ClientSize.Width)
     throw new Exception("Countdown text or its final digit is clipped");
    window.SnapshotEpisodePrompts("episode-credits-alone");
    window.TogglePause();EpisodeWait(()=>window.engine.State==4,2000,"Episode pause failed");
    double remaining=window.episodeCountdown;WaitUi(1300);
    if(window.currentMedia!=first || window.episodeCountdown<remaining-.5)throw new Exception("Countdown advanced while paused");
    window.lastActivity=DateTime.UtcNow;window.RefreshOverlays();WaitUi(250);
    if(window.nextEpisodePrompt.Bottom>window.overlay.Top-8)throw new Exception("Credits prompt overlaps the player menu");
    window.SnapshotEpisodePrompts("episode-credits-with-menu");
    window.cancelEpisodeButton.PerformClick();window.TogglePause();WaitUi(5500);
    if(window.currentMedia!=first || window.episodeNoticeRow.Visible)throw new Exception("Cancelled countdown still advanced or stayed visible");
    window.SelectRemoteControl(window.nextEpisodeButton);window.SendRemoteTestCommand(14);
    EpisodeWait(()=>window.currentMedia==second && window.engine.State==3 && window.engine.Time>100,6000,"Remote next-episode confirmation failed");
    if(window.introPrompt.Visible || window.nextEpisodePrompt.Visible)throw new Exception("An unmarked episode has premature prompts");
    window.autoEpisodes=false;window.engine.Position=.95f;
    EpisodeWait(()=>window.engine.State==6,4000,"Synthetic episode did not end");WaitUi(5500);
    if(window.currentMedia!=second || window.episodeCountdown>=0)throw new Exception("Disabled autoplay was ignored");
    window.autoEpisodes=true;
    EpisodeWait(()=>window.currentMedia==third && window.engine.State==3,8000,"Natural-end episode transition failed");
    if(window.NextEpisode()!=null || window.nextEpisodeButton.Visible)throw new Exception("Last episode points outside queue");
    window.engine.Position=.95f;EpisodeWait(()=>window.engine.State==6,4000,"Last episode did not end");WaitUi(1000);
    if(window.currentMedia!=third || window.episodeCountdown>=0)throw new Exception("Last episode looped");
    window.savedIntros[window.SeriesPlaybackKey()]=new Dictionary<string,object>{{"intro_start",1},{"intro_end",5}};
    window.autoEpisodes=false;window.SaveEpisodePreferences();window.autoEpisodes=true;window.savedIntros.Clear();window.LoadEpisodePreferences();
    if(window.autoEpisodes || window.savedIntros.Count!=1)throw new Exception("Episode preferences did not persist");
    window.ReturnFromPlayer();
    if(window.episodeQueue.Count!=0 || window.episodeCountdown>=0 || window.introPrompt.Visible || window.nextEpisodePrompt.Visible || window.WindowState==FormWindowState.Minimized)
     throw new Exception("Player return did not clear independent prompts");
    window.Close();
   }
  } finally {NativePointer.TestButton(false);try{Directory.Delete(folder,true);}catch{}}
 }
}
