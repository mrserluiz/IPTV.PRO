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

// All marker times use milliseconds. Exact timings take priority over optional
// user-adjustable estimates, which are explicitly identified in the player.
public sealed class EpisodeMarkers {
 public long IntroStart = -1, IntroEnd = -1, CreditsStart = -1;
 public bool IntroEstimated,CreditsEstimated;
 public EpisodeMarkers Copy() { return (EpisodeMarkers)MemberwiseClone(); }
 public bool HasIntro(long length) { return IntroStart >= 0 && IntroEnd > IntroStart && (length<=0 || IntroEnd < length); }
 public bool HasCredits(long length) { return CreditsStart > 0 && CreditsStart < length; }
}

public partial class XCIPTVPC {
 List<Entry> episodeQueue = new List<Entry>();
 EpisodeMarkers episodeMarkers = new EpisodeMarkers();
 EpisodeMarkers episodeDetectedMarkers = new EpisodeMarkers();
 Dictionary<string,List<Entry>> seriesEpisodeQueues=new Dictionary<string,List<Entry>>();
 long episodeKnownTime,episodeKnownLength;
 bool episodeAtEnd,episodeQueueRefreshed,episodeQueueRefreshing,episodeLengthFromPlayer;
 DateTime episodeProgressAt;
 bool useEstimatedSkips=true,autoEstimatedCredits=true;
 int estimatedIntroSeconds=90,estimatedCreditsSeconds=90;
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
  IEnumerable<KeyValuePair<string,object>> seasons=Dict(raw);
  if(raw is object[])seasons=Rows(raw).Select(Dict).GroupBy(d=>Get(d,"season","1")).Select(g=>new KeyValuePair<string,object>(g.Key,g.Cast<object>().ToArray()));
  foreach (var season in seasons) foreach (var value in Rows(season.Value)) {
   var data = Dict(value);
   string id=First(data,"id","episode_id");
   if (string.IsNullOrWhiteSpace(id)) continue;
   object info;long duration=0;
   var markers = ReadEpisodeMarkers(data);
   if (data.TryGetValue("info", out info)) {
    var details=Dict(info);object durationValue;
    if(details.TryGetValue("duration_secs",out durationValue))duration=Math.Max(0,MarkerSeconds(durationValue));
    if(duration<=0 && details.TryGetValue("duration",out durationValue))duration=Math.Max(0,MarkerSeconds(durationValue));
    var extra = ReadEpisodeMarkers(details);
    if (extra.IntroStart >= 0) markers.IntroStart = extra.IntroStart;
    if (extra.IntroEnd >= 0) markers.IntroEnd = extra.IntroEnd;
    if (extra.CreditsStart >= 0) markers.CreditsStart = extra.CreditsStart;
   }
   list.Add(new Entry {
    Name="T"+season.Key+" · "+Get(data,"episode_num")+" · "+Get(data,"title"),
    Id=id, Extension=string.IsNullOrWhiteSpace(Get(data,"container_extension"))?"mp4":Get(data,"container_extension").TrimStart('.'),
    Icon=series.Icon, Details=series.Details, FavoriteTarget=series,
    SeasonNumber=EpisodeNumber(season.Key), EpisodeNumber=EpisodeNumber(Get(data,"episode_num")), Markers=markers, DurationMs=duration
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
  if(prompt==nextEpisodePrompt && episodeNotice.Text.Length>0)
   width=Math.Max(width,TextRenderer.MeasureText(episodeNotice.Text,episodeNotice.Font).Width+(episodeCountdown>=0?cancelEpisodeButton.Width:0)+16);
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
  if(showNextEpisodePrompt)PlaceEpisodePrompt(nextEpisodePrompt,nextPromptMotion,video,menuVisible,episodeNotice.Text.Length>0?64:38);
  else HideEpisodePrompt(nextEpisodePrompt,nextPromptMotion);
 }

 void SkipIntro() {
  if (engine==null || !engine.Seekable || recorder!=null || !episodeMarkers.HasIntro(engine.Length)) return;
  long time=engine.Time;
  if (time<episodeMarkers.IntroStart || time>=episodeMarkers.IntroEnd) return;
  engine.SeekTo(episodeMarkers.IntroEnd);
  showIntroPrompt=false;skipIntroButton.Visible=false;
  HideEpisodePrompt(introPrompt,introPromptMotion);
 }

 static bool SameEpisode(Entry one,Entry two) {
  if(one==null || two==null)return false;
  return !string.IsNullOrEmpty(one.Id) && !string.IsNullOrEmpty(two.Id) ? string.Equals(one.Id,two.Id,StringComparison.Ordinal) : ReferenceEquals(one,two);
 }

 void RememberEpisodeQueue(Entry series,List<Entry> list) {
  if(series!=null)seriesEpisodeQueues[SeriesPlaybackKey(series)]=list.OrderBy(e=>e.SeasonNumber).ThenBy(e=>e.EpisodeNumber).ToList();
 }

 Entry NextEpisode() {
  int index=episodeQueue.FindIndex(e=>SameEpisode(e,currentMedia));
  return index>=0 && index+1<episodeQueue.Count ? episodeQueue[index+1] : null;
 }

 static void ApplyEstimatedMarkers(EpisodeMarkers markers,long length,bool enabled,int introSeconds,int creditsSeconds) {
  if(!enabled || length<=0 || length<Math.Max(introSeconds,creditsSeconds)*4000L)return;
  if(introSeconds>0 && !markers.HasIntro(length)) {markers.IntroStart=0;markers.IntroEnd=introSeconds*1000L;markers.IntroEstimated=true;}
  if(creditsSeconds>0 && !markers.HasCredits(length)) {markers.CreditsStart=length-creditsSeconds*1000L;markers.CreditsEstimated=true;}
 }

 void ResolveEpisodeMarkers() {
  var resolved=episodeDetectedMarkers.Copy();object raw;
  string key=SeriesPlaybackKey();
  if(savedIntros.TryGetValue(key,out raw)) {
   var configured=ReadEpisodeMarkers(Dict(raw));
   resolved.IntroStart=configured.IntroStart;resolved.IntroEnd=configured.IntroEnd;
  }
  if(currentMedia!=null && savedCredits.TryGetValue(key+":"+currentMedia.Id,out raw))resolved.CreditsStart=MarkerSeconds(raw);
  ApplyEstimatedMarkers(resolved,episodeKnownLength,useEstimatedSkips,estimatedIntroSeconds,estimatedCreditsSeconds);
  episodeMarkers=resolved;
 }

 void BeginEpisode(Entry entry) {
  episodeGeneration++;
  var parent=entry.FavoriteTarget;
  if(parent==null) {
   var matches=seriesEpisodeQueues.Values.Where(list=>list.Any(e=>SameEpisode(e,entry))).ToList();
   if(matches.Count==1) {var stored=matches[0].First(e=>SameEpisode(e,entry));parent=stored.FavoriteTarget;entry.FavoriteTarget=parent;}
  }
  List<Entry> queue;
  if(parent!=null && seriesEpisodeQueues.TryGetValue(SeriesPlaybackKey(parent),out queue) && queue.Any(e=>SameEpisode(e,entry)))
   episodeQueue=new List<Entry>(queue);
  else {
   episodeQueue=parent==null ? new List<Entry>() : entries.Where(e=>e.FavoriteTarget!=null && e.FavoriteTarget.Id==parent.Id).OrderBy(e=>e.SeasonNumber).ThenBy(e=>e.EpisodeNumber).ToList();
   if(parent!=null && !episodeQueue.Any(e=>SameEpisode(e,entry)))episodeQueue.Add(entry);
   if(parent!=null)RememberEpisodeQueue(parent,episodeQueue);
  }
  episodeDetectedMarkers=(entry.Markers??new EpisodeMarkers()).Copy();
  episodePlaying=episodeCancelled=episodeAtEnd=episodeQueueRefreshed=episodeQueueRefreshing=episodeLengthFromPlayer=false;
  episodeKnownTime=0;episodeKnownLength=entry.DurationMs;episodeProgressAt=DateTime.UtcNow;
  chapterAttempts=0;nextChapterCheck=DateTime.UtcNow;
  episodeCountdown=-1;episodeTick=DateTime.UtcNow;
  ResolveEpisodeMarkers();UpdateEpisodeControls();
 }

 static bool ReachedEpisodeEnd(int state,bool seenPlaying,bool endedEvent,long time,long length,double stalledSeconds) {
  if(!seenPlaying || state==7 || state==4)return false;
  if(endedEvent || state==6)return true;
  if(length<=0 || time<=0)return false;
  if((state==0 || state==5) && time>=length-1500)return true;
  return state==3 && time>=length-400 && stalledSeconds>=2;
 }

 async Task RefreshEndedEpisodeQueue() {
  episodeQueueRefreshed=true;
  var parent=currentMedia==null?null:currentMedia.FavoriteTarget;
  if(parent==null || string.IsNullOrEmpty(host) || string.IsNullOrEmpty(parent.Id))return;
  int generation=episodeGeneration;episodeQueueRefreshing=true;
  try {
   var response=Dict(await Fetch(Api("get_series_info&series_id="+Esc(parent.Id))));object raw;
   if(!response.TryGetValue("episodes",out raw))return;
   var list=ParseEpisodes(raw,parent);
   if(generation!=episodeGeneration || !list.Any(e=>SameEpisode(e,currentMedia)))return;
   RememberEpisodeQueue(parent,list);episodeQueue=list;
  } catch {status.Text="Não foi possível conferir novos episódios no provedor.";}
  finally {if(generation==episodeGeneration){episodeQueueRefreshing=false;UpdateEpisodeControls();}}
 }

 void CancelEpisodePlayback() {
  episodeGeneration++; episodeQueue.Clear(); episodeCountdown=-1;
  episodePlaying=episodeAtEnd=false;episodeQueueRefreshing=false; UpdateEpisodeControls();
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
  double elapsed=Math.Max(0,Math.Min(1,(now-episodeTick).TotalSeconds));episodeTick=now;
  if(episodeQueue.Count==0 || episodeAdvancing || closingCinema || !playbackScreen.Visible || engine==null)return;
  if(state==3)episodePlaying=true;
  long time=engine.Time,length=engine.Length;
  if(length>0){episodeKnownLength=length;episodeLengthFromPlayer=true;}
  if((state==3 || state==4) && time>=0) {
   if(Math.Abs(time-episodeKnownTime)>=50)episodeProgressAt=now;
   episodeKnownTime=time;
  }
  episodeAtEnd=ReachedEpisodeEnd(state,episodePlaying,engine.EndReached,episodeKnownTime,episodeLengthFromPlayer?episodeKnownLength:0,(now-episodeProgressAt).TotalSeconds);
  if(state==7 || ((state==5 || state==0) && !episodeAtEnd)){episodeCountdown=-1;UpdateEpisodeControls();return;}
  if(state==3 && chapterAttempts<8 && now>=nextChapterCheck && episodeKnownLength>0) {
   nextChapterCheck=now.AddSeconds(2);chapterAttempts++;
   try{MergeChapterMarkers(episodeDetectedMarkers,engine.Chapters(),episodeKnownLength);}catch(EntryPointNotFoundException){chapterAttempts=8;}
  }
  ResolveEpisodeMarkers();
  if(episodeAtEnd && NextEpisode()==null && !episodeQueueRefreshed) {
   int generation=episodeGeneration;await RefreshEndedEpisodeQueue();
   if(generation!=episodeGeneration || engine==null || !playbackScreen.Visible)return;
  }
  if(recordDialog || recorder!=null || seeking || !Enabled || busy || episodeQueueRefreshing || (state!=3 && !episodeAtEnd)){UpdateEpisodeControls();return;}
  bool credits=episodeMarkers.HasCredits(episodeKnownLength) && episodeKnownTime>=episodeMarkers.CreditsStart;
  bool trigger=autoEpisodes && !episodeCancelled && episodePlaying && NextEpisode()!=null &&
   (episodeAtEnd || (state==3 && autoCredits && credits && (!episodeMarkers.CreditsEstimated || autoEstimatedCredits)));
  if(!trigger){episodeCountdown=-1;UpdateEpisodeControls();return;}
  if(episodeCountdown<0)episodeCountdown=5;else episodeCountdown-=elapsed;
  UpdateEpisodeControls();
  if(episodeCountdown<=0)await AdvanceEpisode();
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
  bool available=active && (state==3 || state==4 || episodeAtEnd);
  long time=episodeKnownTime,length=episodeKnownLength;
  bool credits=episodeAtEnd || (episodeMarkers.HasCredits(length) && time>=episodeMarkers.CreditsStart);
  showIntroPrompt=available && !credits && episodeMarkers.HasIntro(length) && time>=episodeMarkers.IntroStart && time<episodeMarkers.IntroEnd;
  showNextEpisodePrompt=available && credits && (NextEpisode()!=null || episodeAtEnd);
  skipIntroButton.Text=episodeMarkers.IntroEstimated?"Pular intro · estimativa ▶":"Pular intro ▶";
  skipIntroButton.Visible=showIntroPrompt;skipIntroButton.Enabled=engine!=null && engine.Seekable;
  buttonHints.SetToolTip(skipIntroButton,skipIntroButton.Enabled ? episodeMarkers.IntroEstimated ? "Tempo aproximado: pular até "+Clock(episodeMarkers.IntroEnd)+". Ajuste em Configurações gerais." : "Pular até "+Clock(episodeMarkers.IntroEnd) : "Esta fonte não permite avançar no vídeo.");
  nextEpisodeButton.Visible=showNextEpisodePrompt && NextEpisode()!=null;
  nextEpisodeButton.Enabled=!episodeAdvancing;
  bool countdown=showNextEpisodePrompt && episodeCountdown>=0;
  bool estimated=showNextEpisodePrompt && episodeMarkers.CreditsEstimated && !episodeAtEnd && !episodeCancelled;
  bool last=showNextEpisodePrompt && NextEpisode()==null;
  episodeNoticeRow.Visible=countdown || estimated || last;
  cancelEpisodeButton.Visible=countdown;
  episodeNotice.Text=countdown ? "PRÓXIMO EM "+Math.Max(1,(int)Math.Ceiling(episodeCountdown))+" s"+(estimated?" · ESTIMATIVA":"") :
   last ? episodeQueueRefreshing?"Conferindo próximos episódios…":"Último episódio disponível no catálogo" : estimated?"CRÉDITOS ESTIMADOS · AJUSTÁVEL":"";
  if(!showIntroPrompt)HideEpisodePrompt(introPrompt,introPromptMotion);
  if(!showNextEpisodePrompt)HideEpisodePrompt(nextEpisodePrompt,nextPromptMotion);
 }

 string SeriesPlaybackKey() {return SeriesPlaybackKey(currentMedia==null?null:currentMedia.FavoriteTarget);}
 string SeriesPlaybackKey(Entry series) {
  string identity=(host??"")+"\n"+(username??"")+"\n"+(series==null?"":series.Id);
  using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-","");
 }

 void LoadEpisodePreferences() {
  try {
   string path=Path.Combine(dataDir,"series-playback.json");
   if (!File.Exists(path)) return;
   var saved=Dict(new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path)));
   autoEpisodes=Get(saved,"autoplay","True").Equals("True",StringComparison.OrdinalIgnoreCase);
   autoCredits=Get(saved,"skipCredits","True").Equals("True",StringComparison.OrdinalIgnoreCase);
   useEstimatedSkips=Get(saved,"estimatedSkips","True").Equals("True",StringComparison.OrdinalIgnoreCase);
   autoEstimatedCredits=Get(saved,"autoEstimatedCredits","True").Equals("True",StringComparison.OrdinalIgnoreCase);
   estimatedIntroSeconds=ReadEstimatedSeconds(saved,"estimatedIntroSeconds",90);
   estimatedCreditsSeconds=ReadEstimatedSeconds(saved,"estimatedCreditsSeconds",90);
   object raw;
   if (saved.TryGetValue("intros",out raw)) savedIntros=Dict(raw);
   if (saved.TryGetValue("credits",out raw)) savedCredits=Dict(raw);
  } catch { status.Text="Não foi possível carregar os ajustes de episódios."; }
 }

 void SaveEpisodePreferences() {
  try {
   Directory.CreateDirectory(dataDir);
   string path=Path.Combine(dataDir,"series-playback.json"), temporary=path+".tmp";
   var saved=new Dictionary<string,object>{{"autoplay",autoEpisodes},{"skipCredits",autoCredits},{"estimatedSkips",useEstimatedSkips},{"autoEstimatedCredits",autoEstimatedCredits},{"estimatedIntroSeconds",estimatedIntroSeconds},{"estimatedCreditsSeconds",estimatedCreditsSeconds},{"intros",savedIntros},{"credits",savedCredits}};
   File.WriteAllText(temporary,new JavaScriptSerializer().Serialize(saved));
   if (File.Exists(path)) File.Replace(temporary,path,null); else File.Move(temporary,path);
  } catch { MessageBox.Show(this,"Os ajustes valem nesta sessão, mas não foi possível salvá-los.","Episódios"); }
 }

 static int ReadEstimatedSeconds(Dictionary<string,object> saved,string key,int fallback) {
  int value;return int.TryParse(Get(saved,key),out value) && value>=0 && value<=600?value:fallback;
 }

 string EpisodeDiagnostics() {
  return "XCIPTV-PC "+AppUpdater.CurrentVersion.ToString(3)+Environment.NewLine+
   "Episódios reconhecidos: "+episodeQueue.Count+"; próximo: "+(NextEpisode()==null?"ausente":"disponível")+Environment.NewLine+
   "Player: "+(engine==null?"não iniciado":engine.State.ToString())+"; fim recebido: "+(engine!=null && engine.EndReached)+"; fim reconhecido: "+episodeAtEnd+Environment.NewLine+
   "Tempo: "+Clock(episodeKnownTime)+" / "+Clock(episodeKnownLength)+Environment.NewLine+
   "Abertura: "+(episodeMarkers.HasIntro(episodeKnownLength)?episodeMarkers.IntroEstimated?"estimativa":"marcação":"não informada")+
   "; créditos: "+(episodeMarkers.HasCredits(episodeKnownLength)?episodeMarkers.CreditsEstimated?"estimativa":"marcação":"não informados")+Environment.NewLine+
   "Automático: "+autoEpisodes+"; antecipar créditos: "+autoCredits+"; estimativas: "+useEstimatedSkips+"; automático estimado: "+autoEstimatedCredits;
 }

 string EpisodeTimingSummary() {
  return "Abertura: "+(episodeMarkers.HasIntro(episodeKnownLength)?(episodeMarkers.IntroEstimated?"estimativa até ":"marcação até ")+Clock(episodeMarkers.IntroEnd):"sem marcação")+Environment.NewLine+
   "Créditos: "+(episodeMarkers.HasCredits(episodeKnownLength)?episodeMarkers.CreditsEstimated?"estimativa nos últimos "+estimatedCreditsSeconds+" s":"marcação em "+Clock(episodeMarkers.CreditsStart):"sem marcação")+Environment.NewLine+
   "Próximo: "+(NextEpisode()==null?"nenhum disponível no catálogo":NextEpisode().Name)+Environment.NewLine+
   "Passagem automática: "+(autoEpisodes?"ligada":"desligada");
 }

 void ShowEpisodeOptions() {
  if(episodeQueue.Count==0 || engine==null)return;
  recordDialog=true;
  try {
   using(var dialog=new Form {Text="Abertura e créditos da série",ClientSize=new Size(620,520),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}) {
    var source=new Label {Text=EpisodeTimingSummary(),Location=new Point(20,15),Size=new Size(580,88),AutoEllipsis=true};
    var defaults=new Label {Text="Estimativas padrão para séries sem marcações (segundos)",Location=new Point(20,112),Size=new Size(580,25)};
    var introEstimateLabel=new Label {Text="Abertura até:",Location=new Point(20,146),AutoSize=true};
    var introEstimate=new NumericUpDown {Minimum=0,Maximum=600,Value=estimatedIntroSeconds,Location=new Point(155,142),Width=90};
    var creditEstimateLabel=new Label {Text="Últimos segundos:",Location=new Point(280,146),AutoSize=true};
    var creditEstimate=new NumericUpDown {Minimum=0,Maximum=600,Value=estimatedCreditsSeconds,Location=new Point(450,142),Width=90};
    var approximateNote=new Label {Text="0 desativa a estimativa correspondente. Estimativas podem variar e encurtar cenas; prefira as marcações exatas abaixo quando souber os tempos.",Location=new Point(20,178),Size=new Size(580,42)};
    object raw;bool hasIntro=savedIntros.TryGetValue(SeriesPlaybackKey(),out raw);
    var manualIntro=new CheckBox {Text="Usar abertura exata nesta série",Checked=hasIntro,AutoSize=true,Location=new Point(20,230)};
    var introLabel=new Label {Text="Início / fim (s)",Location=new Point(20,270),AutoSize=true};
    var start=new NumericUpDown {Minimum=0,Maximum=86400,Value=Math.Min(86400,Math.Max(0,episodeMarkers.IntroStart/1000)),Location=new Point(155,265),Width=90};
    var end=new NumericUpDown {Minimum=0,Maximum=86400,Value=Math.Min(86400,Math.Max(0,episodeMarkers.IntroEnd/1000)),Location=new Point(265,265),Width=90};
    var markIntro=new Button {Text="Fim = posição atual",Location=new Point(390,261),Size=new Size(190,30)};
    markIntro.Click+=(s,e)=>{end.Value=Math.Min(86400,Math.Max(0,engine.Time/1000));manualIntro.Checked=true;};
    bool hasCredits=savedCredits.ContainsKey(SeriesPlaybackKey()+":"+currentMedia.Id);
    var manualCredits=new CheckBox {Text="Usar início exato dos créditos neste episódio",Checked=hasCredits,AutoSize=true,Location=new Point(20,315)};
    var creditLabel=new Label {Text="Início (segundos)",Location=new Point(20,355),AutoSize=true};
    var creditTime=new NumericUpDown {Minimum=0,Maximum=86400,Value=Math.Min(86400,Math.Max(0,episodeMarkers.CreditsStart/1000)),Location=new Point(155,350),Width=110};
    var markCredits=new Button {Text="Usar posição atual",Location=new Point(300,346),Size=new Size(280,30)};
    markCredits.Click+=(s,e)=>{creditTime.Value=Math.Min(86400,Math.Max(0,engine.Time/1000));manualCredits.Checked=true;};
    var note=new Label {Text="As marcas exatas têm preferência sobre estimativas. A abertura é salva por série; o início exato dos créditos é salvo só neste episódio.",Location=new Point(20,401),Size=new Size(580,42)};
    var copy=new Button {Text="Copiar diagnóstico",Location=new Point(20,465),Size=new Size(180,30)};
    copy.Click+=(s,e)=>{try{Clipboard.SetText(EpisodeDiagnostics());copy.Text="Diagnóstico copiado";}catch{MessageBox.Show(dialog,EpisodeDiagnostics(),"Reprodução");}};
    var save=new Button {Text="Salvar",Location=new Point(400,465),Size=new Size(85,30)};
    var cancel=new Button {Text="Cancelar",DialogResult=DialogResult.Cancel,Location=new Point(505,465),Size=new Size(85,30)};
    save.Click+=(s,e)=>{
     if(manualIntro.Checked && (end.Value<=start.Value || (episodeKnownLength>0 && end.Value*1000>=episodeKnownLength))) {MessageBox.Show(dialog,"O fim da abertura deve ser maior que o início e menor que a duração do episódio.");return;}
     if(manualCredits.Checked && (creditTime.Value<=0 || (episodeKnownLength>0 && creditTime.Value*1000>=episodeKnownLength))) {MessageBox.Show(dialog,"Informe o início dos créditos dentro da duração do episódio.");return;}
     dialog.DialogResult=DialogResult.OK;
    };
    dialog.Controls.AddRange(new Control[]{source,defaults,introEstimateLabel,introEstimate,creditEstimateLabel,creditEstimate,approximateNote,manualIntro,introLabel,start,end,markIntro,manualCredits,creditLabel,creditTime,markCredits,note,copy,save,cancel});
    dialog.AcceptButton=save;dialog.CancelButton=cancel;
    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
    estimatedIntroSeconds=(int)introEstimate.Value;estimatedCreditsSeconds=(int)creditEstimate.Value;
    if(manualIntro.Checked)savedIntros[SeriesPlaybackKey()]=new Dictionary<string,object>{{"intro_start",start.Value},{"intro_end",end.Value}};
    else savedIntros.Remove(SeriesPlaybackKey());
    if(manualCredits.Checked)savedCredits[SeriesPlaybackKey()+":"+currentMedia.Id]=creditTime.Value;
    else savedCredits.Remove(SeriesPlaybackKey()+":"+currentMedia.Id);
    episodeCountdown=-1;ResolveEpisodeMarkers();SaveEpisodePreferences();
   }
  } finally {recordDialog=false;episodeTick=lastActivity=DateTime.UtcNow;UpdateEpisodeControls();}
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
  var unmarked=new EpisodeMarkers();ApplyEstimatedMarkers(unmarked,1800000,true,90,90);
  if(!unmarked.IntroEstimated || !unmarked.CreditsEstimated || unmarked.IntroEnd!=90000 || unmarked.CreditsStart!=1710000)throw new Exception("Missing markers did not receive explicit configurable estimates");
  var exact=markers.Copy();ApplyEstimatedMarkers(exact,3000000,true,60,60);
  if(exact.IntroEstimated || exact.CreditsEstimated || exact.IntroEnd!=markers.IntroEnd || exact.CreditsStart!=markers.CreditsStart)throw new Exception("Estimates overwrote exact markers");
  var shortVideo=new EpisodeMarkers();ApplyEstimatedMarkers(shortVideo,20000,true,90,90);
  if(shortVideo.HasIntro(20000) || shortVideo.HasCredits(20000))throw new Exception("Long default estimates applied to a short clip");
  var flat=ParseEpisodes(new JavaScriptSerializer().DeserializeObject("[{\"episode_id\":\"flat\",\"season\":2,\"episode_num\":3,\"container_extension\":\"\",\"info\":{\"duration_secs\":2400}}]"),series);
  if(flat.Count!=1 || flat[0].DurationMs!=2400000 || flat[0].Extension!="mp4")throw new Exception("Alternate provider episode metadata failed");
  if(!SameEpisode(new Entry{Id="stable"},new Entry{Id="stable"}) || SameEpisode(new Entry{Id="one"},new Entry{Id="two"}))throw new Exception("Stable episode identity failed");
  if(!ReachedEpisodeEnd(6,true,false,1000,0,0) || !ReachedEpisodeEnd(5,true,true,0,0,0) || !ReachedEpisodeEnd(5,true,false,99500,100000,0) || !ReachedEpisodeEnd(3,true,false,99900,100000,3))throw new Exception("Native end-state recovery failed");
  if(ReachedEpisodeEnd(4,true,true,99900,100000,3) || ReachedEpisodeEnd(7,true,true,99900,100000,3) || ReachedEpisodeEnd(5,true,false,50000,100000,3) || ReachedEpisodeEnd(3,false,true,1000,0,0))throw new Exception("Pause, errors or incomplete playback treated as episode end");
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
    window.entries=new List<Entry>{first,second,third};window.RememberEpisodeQueue(series,window.entries);
    // Reproduce a reconstructed selected item and a changed/filtered catalog.
    first=new Entry{Id=first.Id,Name=first.Name,Url=first.Url,Markers=first.Markers};
    window.entries=new List<Entry>();window.kind="vod";window.episodes=false;
    window.engine=new EmbeddedVlc(executable,true);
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
    EpisodeWait(()=>window.engine.State==6,4000,"Synthetic episode did not end");EpisodeWait(()=>window.engine.EndReached,1000,"VLC did not publish the real end-of-media event");WaitUi(5500);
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
    var estimateSeries=new Entry{Id="estimated-series",Name="Série sem marcações"};
    var estimateOne=new Entry{Id="estimated-1",Name="Episódio sem marcações",Url=new Uri(path).AbsoluteUri,FavoriteTarget=estimateSeries};
    var estimateTwo=new Entry{Id="estimated-2",Name="Próximo sem marcações",Url=estimateOne.Url,FavoriteTarget=estimateSeries};
    window.RememberEpisodeQueue(estimateSeries,new List<Entry>{estimateOne,estimateTwo});
    window.useEstimatedSkips=window.autoEstimatedCredits=window.autoCredits=window.autoEpisodes=true;
    window.estimatedIntroSeconds=5;window.estimatedCreditsSeconds=8;
    var selected=new Entry{Id=estimateOne.Id,Name=estimateOne.Name,Url=estimateOne.Url};
    var estimatedStart=window.StartMedia(selected);
    EpisodeWait(()=>estimatedStart.IsCompleted && window.engine.State==3 && window.engine.Time>300 && window.skipIntroButton.Visible,6000,"Unmarked episode did not show an estimated intro prompt");estimatedStart.GetAwaiter().GetResult();
    if(!window.episodeMarkers.IntroEstimated || !window.skipIntroButton.Text.Contains("estimativa") || selected.FavoriteTarget==null || window.NextEpisode()==null)throw new Exception("Estimated intro or cached sequence recovery failed");
    window.SnapshotEpisodePrompts("episode-estimated-intro");window.skipIntroButton.PerformClick();
    EpisodeWait(()=>window.engine.Time>=4900,3000,"Estimated intro did not seek using VLC time");
    window.engine.SeekTo(33000);
    EpisodeWait(()=>window.episodeCountdown>=0 && window.nextEpisodePrompt.Visible && window.episodeNotice.Text.Contains("ESTIMATIVA"),4000,"Estimated credits did not show a clearly labeled countdown");
    window.SnapshotEpisodePrompts("episode-estimated-credits");
    EpisodeWait(()=>window.currentMedia.Id==estimateTwo.Id && window.engine.State==3,8000,"Estimated credits did not automatically start the next cached episode");
    window.SaveEpisodePreferences();window.estimatedIntroSeconds=90;window.estimatedCreditsSeconds=90;window.LoadEpisodePreferences();
    if(window.estimatedIntroSeconds!=5 || window.estimatedCreditsSeconds!=8 || !window.autoEstimatedCredits)throw new Exception("Estimated skip preferences did not persist");
    window.StopPlayback();window.Close();
   }
  } finally {NativePointer.TestButton(false);try{Directory.Delete(folder,true);}catch{}}
 }
}
