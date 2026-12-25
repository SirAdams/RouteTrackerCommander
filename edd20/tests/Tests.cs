using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Windows.Forms;
using EliteDangerousCore;
using EDDiscovery.UserControls;
using EliteDangerousCore.DB;
class Tests {
 static int checks;
 static void Assert(bool value,string reason){checks++;if(!value)throw new Exception(reason);}
 [STAThread] static void Main(string[] args) {
 var dependencies=args.Length>0?Path.GetFullPath(args[0]):AppDomain.CurrentDomain.BaseDirectory;
 AppDomain.CurrentDomain.AssemblyResolve+=(sender,e)=>{var n=new AssemblyName(e.Name).Name;var p=Path.Combine(dependencies,n+(n=="EDDiscovery"?".exe":".dll"));return File.Exists(p)?Assembly.LoadFrom(p):null;};
 try {Run(dependencies);} catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;} finally {Cleanup();} }
 static void Cleanup(){UserDatabase.Instance.Stop();}
 static readonly BindingFlags hidden=BindingFlags.Instance|BindingFlags.NonPublic;
 static object Field(object p,string name){return typeof(CommanderSurveyorPanel).GetField(name,hidden).GetValue(p);}
 static void Call(object p,string name,params object[] args){typeof(CommanderSurveyorPanel).GetMethod(name,hidden).Invoke(p,args);}
 static void SetField(object p,string name,object value){typeof(CommanderSurveyorPanel).GetField(name,hidden).SetValue(p,value);}
 static void StartupRegression(){
 // Bind the real host callback without constructing/showing a main window or calling its logic.
 var host=(EDDiscovery.EDDiscoveryForm)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(EDDiscovery.EDDiscoveryForm));
 System.GC.SuppressFinalize(host);
 Assert(System.Windows.Forms.Application.OpenForms.Count==0,"Regression needs startup without open windows");
 foreach(var name in new[]{"RequestHistory","GetShipLoadout"}) {
  var field=typeof(EDDDLLInterfaces.EDDDLLIF.EDDCallBacks).GetField(name);
  var method=typeof(EDDiscovery.EDDiscoveryForm).GetMethod("DLL"+name,hidden);
  Assert(method!=null,"Host callback method exists: "+name);
  object boxed=new EDDDLLInterfaces.EDDDLLIF.EDDCallBacks();
  field.SetValue(boxed,Delegate.CreateDelegate(field.FieldType,host,method));
  Assert(Object.ReferenceEquals(ResolveHostForTest((EDDDLLInterfaces.EDDDLLIF.EDDCallBacks)boxed),host),"Host found before window shown via "+name);
 }
 Assert(ResolveHostForTest(new EDDDLLInterfaces.EDDDLLIF.EDDCallBacks())==null,"Missing callbacks handled safely");
 }
 static void ShutdownRegression(){
 var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RouteTrackerCommander.dll");
 var caller=new EliteDangerousCore.DLL.EDDDLLCaller();
 Assert(caller.Load(path),"Actual host loader loads plugin DLL");
 Assert(caller.UnLoad(),"Actual host unload calls EDDTerminate without binder error");
 Assert(!caller.UnLoad(),"Repeated host unload safe");
 Assert(caller.Load(path),"Plugin reload after unload");
 Assert(!caller.Init("19.1.11",null,AppDomain.CurrentDomain.BaseDirectory,new EDDDLLInterfaces.EDDDLLIF.EDDCallBacks()),"Missing host rejected by initialise");
 Assert(caller.UnLoad(),"Shutdown safe after failed initialise");
 var plugin=new RouteTrackerCommander.RouteTrackerCommanderEDDClass();
 plugin.EDDTerminate();plugin.EDDTerminate();
 Assert(true,"Terminate itself is repeatable");
 }
 static EDDiscovery.EDDiscoveryForm ResolveHostForTest(EDDDLLInterfaces.EDDDLLIF.EDDCallBacks callbacks) {
 return (EDDiscovery.EDDiscoveryForm)typeof(RouteTrackerCommander.RouteTrackerCommanderEDDClass).GetMethod("ResolveHost",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{callbacks}); }
 static void Run(string hostDirectory){
 ShutdownRegression(); StartupRegression();
 var plugin=new RouteTrackerCommander.RouteTrackerCommanderEDDClass();
 Assert(plugin.EDDInitialise("19.1.11.0",null,new EDDDLLInterfaces.EDDDLLIF.EDDCallBacks()).Contains("requires"),"Wrong host version rejected clearly");



 var themeType=Assembly.Load("ExtendedControls").GetType("ExtendedControls.Theme");
 themeType.GetProperty("Current").SetValue(null,Activator.CreateInstance(themeType));
 var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-state",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
 EliteDangerousCore.EliteConfigInstance.InstanceOptions=EDDiscovery.EDDOptions.Instance;
 typeof(EDDiscovery.EDDOptions).GetProperty("UserDatabasePath").SetValue(EDDiscovery.EDDOptions.Instance,Path.Combine(folder,"user.sqlite"));
 UserDatabase.Instance.Initialize();
 EDDiscovery.EDDProfiles.Instance.LoadProfiles(null);
 GlobalBookMarkList.LoadBookmarks();
 var points=new List<SavedRouteClass.SystemEntry>{new SavedRouteClass.SystemEntry("Sol","",0,0,0),new SavedRouteClass.SystemEntry("Next","",10,0,0),new SavedRouteClass.SystemEntry("End","",20,0,0)};
 Assert(new SavedRouteClass("Alpha",points).Add(),"Create fixture A");
 Assert(new SavedRouteClass("Beta",points).Add(),"Create fixture B");
 using(var panel=new CommanderRouteTracker()) {
 Call(panel,"ApplyCommander",1,true);
 Call(panel,"LoadRoute","Alpha",1);
 panel.PutSetting("routecontrol","autocopy;showfuel;");panel.PutSetting("wordwrap",true);
 panel.PutSetting("font","Arial,12");
 Call(panel,"ApplyCommander",1,true);
 Assert((int)Field(panel,"manualTarget")==1,"Same commander retains manual point");
 ((System.Collections.Generic.SortedList<string,string>)Field(panel,"drawsystemtext")).Add("body","Old commander planet");
 SetField(panel,"drawsystemsignallist","Old signals");SetField(panel,"drawsystemvalue",123L);
 SetField(panel,"scansummarytext","Old summary");SetField(panel,"starclass","Old star");
 SetField(panel,"bodies_found",9);SetField(panel,"all_found",true);
 SetField(panel,"lastsystemonroute","Next");SetField(panel,"instartjump",true);
 Call(panel,"ApplyCommander",2,true);
 Assert(panel.GetSetting("route","")=="","New commander has no route");
 Assert(Field(panel,"currentRoute")==null,"Previous route removed from memory");
 Assert(((System.Collections.Generic.SortedList<string,string>)Field(panel,"drawsystemtext")).Count==0,"Previous body search results cleared");
 Assert((string)Field(panel,"drawsystemsignallist")=="","Previous signals cleared");
 Assert((long)Field(panel,"drawsystemvalue")==0,"Previous scan value cleared");
 Assert((string)Field(panel,"scansummarytext")=="","Previous summary cleared");
 Assert((string)Field(panel,"starclass")=="" && (int)Field(panel,"bodies_found")==0 && !(bool)Field(panel,"all_found"),"Previous title statistics cleared");
 Assert(((System.Windows.Forms.Control)Field(panel,"extPictureBoxRoute")).Visible,"No-route message visible");
 Assert(!((System.Windows.Forms.Control)Field(panel,"extPictureBoxScrollSystemDetails")).Visible,"No-route body details hidden");
 Assert(!((System.Windows.Forms.Control)Field(panel,"extPictureBoxFuel")).Visible,"No-route fuel hidden");
 Assert(((string[])Field(panel,"searchesactivetext")).Length==0,"Tracker does not inherit default planetary searches");
 // A stored legacy search must not reappear while this commander has no route.
 panel.PutSetting("Searches","legacy search");Call(panel,"PopulateCtrlList");Call(panel,"SetVisibility",false);
 Assert(!((System.Windows.Forms.Control)Field(panel,"extPictureBoxScrollSystemDetails")).Visible,"Stored searches cannot replace empty route view");
 Call(panel,"CalculateThenDrawSystemSignals",new EliteDangerousCore.SystemClass(0,0,0,"Sol"));
 Call(panel,"CalculateThenDrawScanSummary",new EliteDangerousCore.SystemClass(0,0,0,"Sol"));
 Assert(((System.Collections.Generic.SortedList<string,string>)Field(panel,"drawsystemtext")).Count==0,"No-route updates do not run scan queries");
 Assert(Field(panel,"lastsystemonroute")==null,"Clipboard cache cleared");
 Assert(!(bool)Field(panel,"instartjump"),"Jump flag reset");
 Assert(!panel.GetSetting("wordwrap",false),"New commander defaults");
 Call(panel,"LoadRoute","Missing route",-1);Call(panel,"DrawRoute",(object)null);Call(panel,"SetVisibility",false);
 Assert(Field(panel,"currentRoute")==null && (int)Field(panel,"manualTarget")==-1,"Deleted route falls back to empty state");
 Assert(((System.Windows.Forms.Control)Field(panel,"extPictureBoxRoute")).Visible,"Deleted route shows no-route message");
 Call(panel,"LoadRoute","Beta",-1);Call(panel,"SetVisibility",false);
 Assert(((System.Windows.Forms.Control)Field(panel,"extPictureBoxScrollSystemDetails")).Visible,"Selected route restores configured detail view");
 panel.PutSetting("routecontrol","showJumps;");
 Call(panel,"ApplyCommander",1,true);
 Assert(((SavedRouteClass)Field(panel,"currentRoute")).Name=="Alpha","Route A reloaded");
 Assert((int)Field(panel,"manualTarget")==1,"Manual point A reloaded");
 Assert((string)Field(panel,"routecontrolsettings")=="autocopy;showfuel;","Copy and display settings A reloaded");
 Assert(panel.GetSetting("wordwrap",false),"Word wrap A reloaded");
 SetField(panel,"cur_sys",new EliteDangerousCore.SystemClass(10,0,0,"Next"));
 Call(panel,"CheckManualTarget");
 Assert(panel.GetSetting("routepos",-1)==2,"Arrival progress saved immediately");
 Call(panel,"ApplyCommander",2,true);
 Assert(((SavedRouteClass)Field(panel,"currentRoute")).Name=="Beta","Route B reloaded");
 Assert((int)Field(panel,"manualTarget")==-1,"Automatic mode B retained");
 Assert((string)Field(panel,"routecontrolsettings")=="showJumps;","Copy disabled for B");
 Call(panel,"ApplyCommander",1,true);
 Assert((int)Field(panel,"manualTarget")==2,"Updated point A retained");
 Call(panel,"LoadRoute","Alpha",500);
 Assert((int)Field(panel,"manualTarget")==-1,"Invalid manual position resets to automatic");
 Call(panel,"LoadRoute","Alpha",1);
 }
 using(var reopened=new CommanderRouteTracker()) {
 Call(reopened,"ApplyCommander",1,true);
 Assert(((SavedRouteClass)Field(reopened,"currentRoute")).Name=="Alpha","Reopened panel restores route");
 Assert((int)Field(reopened,"manualTarget")==1,"Reopened panel restores point");
 Call(reopened,"ApplyCommander",-1,true);
 Assert(Field(reopened,"currentRoute")==null,"Hidden commander separated");
 Call(reopened,"ApplyCommander",1,true);
 Assert(((SavedRouteClass)Field(reopened,"currentRoute")).Name=="Alpha","Real commander restored after hidden");
 }
 using(var fresh=new CommanderRouteTracker()) {
 Call(fresh,"ApplyCommander",3,false);
 Assert(Field(fresh,"ctrlset")==null && Field(fresh,"currentRoute")==null,"Initial commander selection is safe before control settings load");
 }
 using(var surveyor=new CommanderSurveyorPanel()) {
 Call(surveyor,"PopulateCtrlList");SetField(surveyor,"routecontrolsettings","");Call(surveyor,"SetVisibility",false);
 Assert(((string[])Field(surveyor,"searchesactivetext")).Length>0,"Surveyor retains default body searches");
 Assert(((System.Windows.Forms.Control)Field(surveyor,"extPictureBoxScrollSystemDetails")).Visible,"Surveyor without a route still shows body details");
 Assert(!((System.Windows.Forms.Control)Field(surveyor,"extPictureBoxRoute")).Visible,"Surveyor without a route has no route message");
 }
 using(var legacy=new UserControlCommonBase()){legacy.DBBaseName="RouteTracker";Assert(legacy.GetSetting("route","")=="","Original tracker untouched");}
 using(var clipboardPanel=new CommanderRouteTracker()) {
 Call(clipboardPanel,"ApplyCommander",7,true);
 string copied=null;int copyCount=0;Action<string> writer=s=>{copied=s;copyCount++;};
 var copyMethod=typeof(CommanderSurveyorPanel).GetMethod("CopyDisplayedRouteTarget",hidden);
 Func<bool> copy=()=> (bool)copyMethod.Invoke(clipboardPanel,new object[]{writer});
 Assert(!copy() && copyCount==0,"Empty profile leaves clipboard untouched");
 Call(clipboardPanel,"LoadRoute","Alpha",1);
 Assert(!copy(),"New route cannot copy a stale target before drawing");
 SetField(clipboardPanel,"routecontrolsettings","");
 var here=new EliteDangerousCore.SystemClass(0,0,0,"Sol");
 SetField(clipboardPanel,"cur_sys",here);Call(clipboardPanel,"DrawRoute",here);
 Assert(((System.Windows.Forms.Control)Field(clipboardPanel,"copyRouteTargetButton")).Enabled,"Copy button enabled for displayed waypoint");
 Assert(copy() && copied=="Next","Manual copy uses displayed waypoint with auto-copy disabled");
 copied="Overwritten";
 Assert(copy() && copied=="Next" && copyCount==2,"Same waypoint can be copied again after clipboard overwrite");
 Assert((int)Field(clipboardPanel,"manualTarget")==1,"Copy does not advance route progress");
 SetField(clipboardPanel,"manualTarget",2);Call(clipboardPanel,"DrawRoute",here);
 Assert(copy() && copied=="End","Changed displayed waypoint replaces copied target");
 Call(clipboardPanel,"DrawRoute",(object)null);
 Assert(!copy(),"Missing current position clears target");
 Call(clipboardPanel,"DrawRoute",here);Call(clipboardPanel,"LoadRoute","Beta",-1);
 Assert(!copy(),"Switching route clears previous target");
 Call(clipboardPanel,"DrawRoute",here);Call(clipboardPanel,"ApplyCommander",8,false);
 Assert(!copy() && !((System.Windows.Forms.Control)Field(clipboardPanel,"copyRouteTargetButton")).Enabled,"Commander switch clears and disables copy");
 }
 SavedRouteRefreshRegression(points);
 ExpeditionReverseAndProgressRegression(points);
 TranslationRegression(hostDirectory);
 Console.WriteLine("PASS: "+checks+" assertions; isolated database: "+folder);
 }

 static void SavedRouteRefreshRegression(List<SavedRouteClass.SystemEntry> points)
 {
  const string name = "Explorer's route";
  var refresh = typeof(CommanderSurveyorPanel).GetMethod("RefreshSavedRoute", hidden);
  var original = new SavedRouteClass(name, new List<SavedRouteClass.SystemEntry>(points));
  Assert(original.Add(), "Create the expedition tracked by both commanders");
  using (var tracker = new CommanderRouteTracker())
  {
   Call(tracker, "ApplyCommander", 10, true);
   Call(tracker, "LoadRoute", name, 2);
   Call(tracker, "ApplyCommander", 9, true);
   Call(tracker, "LoadRoute", name, 2);
   SetField(tracker, "routecontrolsettings", "");
   var here = new EliteDangerousCore.SystemClass(12, 0, 0, "Between waypoints");
   Call(tracker, "DrawRoute", here);
   Assert((string)Field(tracker, "displayedRouteTarget") == "End", "Tracker initially points towards the original finish");
   Assert(!(bool)refresh.Invoke(tracker, null), "Unchanged route keeps the cached geometry and progress");

   // Expedition overwrites by deleting and recreating the route under the same name.
   Assert(original.Delete(), "Remove the route being overwritten");
   var reversed = new SavedRouteClass(name, new List<SavedRouteClass.SystemEntry>(points));
   reversed.ReverseSystemList();
   Assert(reversed.Add(), "Resave the route with the same name and reversed waypoints");

   Assert((bool)refresh.Invoke(tracker, null), "An open tracker detects the overwrite without reselecting the route");
   var loaded = (SavedRouteClass)Field(tracker, "currentRoute");
   Assert(loaded.Id == reversed.Id && loaded.Systems[0].Name == "End" && loaded.Systems[2].Name == "Sol",
          "Tracker adopts the newly saved direction and route ID");
   Assert((int)Field(tracker, "manualTarget") == -1 && tracker.GetSetting("routepos", 2) == -1,
          "A manual index from the old order is cleared in memory and settings");
   Call(tracker, "DrawRoute", here);
   Assert((string)Field(tracker, "displayedRouteTarget") == "Next" && tracker.GetRouteClosest(here).finalsystem.Name == "Sol",
          "Next target and finish match the reversed route with the same ship position");
   string copied = null;
   Assert(tracker.CopyDisplayedRouteTarget(target => copied = target) && copied == "Next", "Clipboard uses the refreshed target");
   Assert(!(bool)refresh.Invoke(tracker, null), "Subsequent checks leave the new snapshot in place");

   Call(tracker, "ApplyCommander", 10, true);
   Assert((int)Field(tracker, "manualTarget") == -1 && tracker.GetSetting("routepos", 2) == -1,
          "Restoring another commander's route after an overwrite clears their old waypoint index");

   Call(tracker, "LoadRoute", name, 1);
   reversed.Systems[1] = new SavedRouteClass.SystemEntry("Next", "Updated waypoint", 11, 0, 0);
   Assert(reversed.Update(), "Save a waypoint note and coordinate edit under the existing route ID");
   Assert((bool)refresh.Invoke(tracker, null), "Edits within the same route ID are picked up");
   loaded = (SavedRouteClass)Field(tracker, "currentRoute");
   Assert(loaded.Systems[1].Note == "Updated waypoint" && loaded.Systems[1].X == 11 && (int)Field(tracker, "manualTarget") == 1,
          "Edits retain the manual target when waypoint order is unchanged");
   Assert(reversed.Delete(), "Remove the saved expedition");
   Assert((bool)refresh.Invoke(tracker, null) && Field(tracker, "currentRoute") == null && (int)Field(tracker, "manualTarget") == -1,
          "Deleting the expedition clears the tracking state");
  }
 }

 static void ExpeditionReverseAndProgressRegression(List<SavedRouteClass.SystemEntry> points)
 {
  const string name = "Expedition reverse regression";
  var route = new SavedRouteClass(name, new List<SavedRouteClass.SystemEntry>(points));
  Assert(route.Add(), "Save original expedition");

  using (var tracker = new CommanderRouteTracker())
  using (var owner = new Form { ShowInTaskbar = false, Opacity = 0 })
  using (var expedition = new UserControlExpedition())
  using (var idleTimer = new Timer())
  {
   var expeditionType = typeof(UserControlExpedition);
   var host = (EDDiscovery.EDDiscoveryForm)System.Runtime.Serialization.FormatterServices
       .GetUninitializedObject(typeof(EDDiscovery.EDDiscoveryForm));
   GC.SuppressFinalize(host);
   var controller = typeof(EDDiscovery.EDDiscoveryForm).GetField("Controller", hidden);
   controller.SetValue(host, System.Runtime.Serialization.FormatterServices.GetUninitializedObject(controller.FieldType));
   typeof(UserControlCommonBase).GetProperty("DiscoveryForm").SetValue(expedition, host);
   expeditionType.GetField("autoupdate", hidden).SetValue(expedition, idleTimer);
   owner.Controls.Add(expedition);
   owner.Show();
   Call(tracker, "ApplyCommander", 11, true);
   Call(tracker, "LoadRoute", name, 0);
   SetField(tracker, "routecontrolsettings", "");

   ((Control)expeditionType.GetField("textBoxRouteName", hidden).GetValue(expedition)).Text = name;
   expedition.AppendOrInsertSystems(-1, route.Systems);
   expeditionType.GetMethod("buttonReverseRoute_Click", hidden).Invoke(expedition, new object[] { null, EventArgs.Empty });
   var beforeSave = SavedRouteClass.GetAllSavedRoutes().Single(r => r.Name == name);
   Assert(beforeSave.Systems.Select(p => p.Name).SequenceEqual(new[] { "Sol", "Next", "End" }),
          "Reverse changes only the expedition editor until saved");

   var confirmed = false;
   using (var confirm = new Timer { Interval = 20 })
   {
    var started = DateTime.UtcNow;
    confirm.Tick += (sender, args) =>
    {
     var dialog = owner.OwnedForms.OfType<ExtendedControls.MessageBoxTheme>().FirstOrDefault();
     if (dialog == null) return;
     if (dialog.MessageText.Contains("route already exists"))
     {
      confirmed = true;
      dialog.Opacity = 0;
      dialog.DialogResult = DialogResult.Yes;
      confirm.Stop();
     }
     else if (DateTime.UtcNow - started > TimeSpan.FromSeconds(2))
     {
      dialog.DialogResult = DialogResult.Cancel;
      confirm.Stop();
     }
    };
    confirm.Start();
    var saved = (bool)expeditionType.GetMethod("SaveGrid", hidden).Invoke(expedition, null);
    Assert(confirmed && saved, "Expedition overwrites the route with its reversed grid");
   }
   var reversed = SavedRouteClass.GetAllSavedRoutes().Single(r => r.Name == name);
   Assert(reversed.Systems.Select(p => p.Name).SequenceEqual(new[] { "End", "Next", "Sol" }),
          "Expedition saves the reverse order");
   var history = new HistoryList();
   controller.FieldType.GetProperty("History").SetValue(controller.GetValue(host), history);
   typeof(HistoryList).GetProperty("CommanderId").SetValue(history, 11);
   typeof(UserControlCommonBase).GetProperty("DiscoveryForm").SetValue(tracker, host);
   Visit(tracker, history, "End", 20, 0, 10000000001, "CarrierJump");
   var refreshed = (SavedRouteClass)Field(tracker, "currentRoute");
   Assert(refreshed.Systems[0].Name == "End", "A journal jump adopts the saved reversal without waiting for the timer");
   AssertCopiedTarget(tracker, "End", "Next");
   Visit(tracker, history, "Intermediate jump", 21, 1, 10000000002, "FSDJump");
   AssertCopiedTarget(tracker, "Intermediate jump", "Next");
   Assert(tracker.GetSetting("routeautopos", -1) == 1, "Automatic progress is stored for the commander");
   Visit(tracker, history, "End", 20, 0, 10000000001, "FSDJump");
   AssertCopiedTarget(tracker, "End", "Next");

   tracker.PutSetting("routepos", 0);
   Call(tracker, "Discoveryform_OnHistoryChange");
   Assert(tracker.GetSetting("routepos", -1) == 1, "Restoring history advances past a reached manual start");
   AssertCopiedTarget(tracker, "Restored at reversed start", "Next");

   tracker.PutSetting("routepos", -1);
   Call(tracker, "Discoveryform_OnHistoryChange");
   var routeBox = (ExtendedControls.ExtPictureBox)Field(tracker, "extPictureBoxRoute");
   var forward = (ExtendedControls.ImageElement.Button)routeBox[2];
   Assert(forward.Enabled, "The forward button is available at the start of the reversed route");
   forward.Click(routeBox, forward, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0));
   Assert(tracker.GetSetting("routepos", -1) == 1, "Entering manual tracking keeps the displayed next point");
   AssertDisplayedTarget(tracker, 20, 0, "End", "Next");
  }

  using (var tracker = new CommanderRouteTracker())
  {
   Call(tracker, "ApplyCommander", 11, true);
   SetField(tracker, "routecontrolsettings", "");
   AssertDisplayedTarget(tracker, 21, 1, "Reopened at intermediate system", "Next");
   Assert(tracker.GetSetting("routeautopos", -1) == 1, "Reopening restores the next automatic point");

   var routeName = tracker.GetSetting("route", "");
   tracker.PutSetting("routepos", -1);
   Call(tracker, "LoadRouteCore", routeName, -1, false);
   AssertDisplayedTarget(tracker, 21, 1, "Resumed automatic tracking", "Next");
   AssertDisplayedTarget(tracker, 10, 0, "Next", "Sol");
   AssertDisplayedTarget(tracker, 11, 1, "Intermediate jump near previous waypoint", "Sol");
   AssertDisplayedTarget(tracker, 0, 0, "Sol", "Sol");

   var saved = SavedRouteClass.GetAllSavedRoutes().Single(r => r.Name == routeName);
   saved.ReverseSystemList();
   Assert(saved.Update(), "Save the opposite direction again");
   var refresh = typeof(CommanderSurveyorPanel).GetMethod("RefreshSavedRoute", hidden);
   Assert((bool)refresh.Invoke(tracker, null), "The second reversal invalidates prior automatic progress");
   AssertDisplayedTarget(tracker, 0, 0, "Sol", "Next");
   AssertDisplayedTarget(tracker, -1, 1, "Intermediate jump after second reversal", "Next");
  }
 }

 static void Visit(CommanderRouteTracker tracker, HistoryList history, string system,
                   double x, double y, ulong address, string eventName)
 {
  var entries = (List<HistoryEntry>)typeof(HistoryList).GetField("historylist", hidden).GetValue(history);
  string number(double v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
  string json = "{\"timestamp\":\"2026-01-01T10:00:00Z\",\"event\":\"" + eventName +
      "\",\"StarSystem\":\"" + system + "\",\"SystemAddress\":" + address +
      ",\"StarPos\":[" + number(x) + "," + number(y) + ",0],\"JumpDist\":1}";
  var entry = HistoryEntry.FromJournalEntry(JournalEntry.CreateJournalEntry(json), entries.LastOrDefault(), null);
  entries.Add(entry);
  Call(tracker, "Discoveryform_OnNewEntry", entry);
 }

 static void AssertDisplayedTarget(CommanderRouteTracker tracker, double x, double y, string system, string target)
 {
  var here = new EliteDangerousCore.SystemClass(x, y, 0, system);
  SetField(tracker, "cur_sys", here);
  Call(tracker, "DrawRoute", here);
  AssertCopiedTarget(tracker, system, target);
 }

 static void AssertCopiedTarget(CommanderRouteTracker tracker, string system, string target)
 {
  string copied = null;
  Assert(tracker.CopyDisplayedRouteTarget(value => copied = value) && copied == target,
         "At " + system + " the copied waypoint must be " + target + ", was " + copied);
 }

 static void TranslationRegression(string hostDirectory)
 {
  if (!File.Exists(Path.Combine(hostDirectory, "polski-pl.tlf"))) return;

  var translator = BaseUtils.TranslatorMkII.Instance;
  var culture = System.Globalization.CultureInfo.InvariantCulture;
  var folders = new[] { hostDirectory };
  Assert(translator.LoadTranslation("polski-pl", culture, folders, 0), "Load the host's Polish translations");
  using (var tracker = new CommanderRouteTracker())
  {
   var tooltips = (System.Windows.Forms.ToolTip)Field(tracker, "toolTip");
   var routeButton = (System.Windows.Forms.Control)Field(tracker, "extButtonSetRoute");
   var updateButton = (System.Windows.Forms.Control)Field(tracker, "updateButton");
   var copyButton = (System.Windows.Forms.Control)Field(tracker, "copyRouteTargetButton");
   Assert(tooltips.GetToolTip(routeButton) == "Wybierz trasę do śledzenia", "Reuse the built-in Route Tracker tooltip");
   Assert(tooltips.GetToolTip(updateButton) == "Sprawdź Dostępność Aktualizacji", "Reuse the host's update action wording");
   var copyTranslation = translator.TryGetValue(BaseUtils.TranslatorMkII.SHAKey("Copy System Name"), out string translated)
       && !String.IsNullOrEmpty(translated) ? translated : "Copy System Name";
   Assert(tooltips.GetToolTip(copyButton) == copyTranslation, "Copy uses the host translation when available and English otherwise");
   Assert(RouteTrackerCommander.TrackerTranslation.PanelTitle == "Śledzenie Trasy — Dowódca", "Reuse the host terms for the panel title");
   Assert(RouteTrackerCommander.TrackerTranslation.Localize("Select route to follow", "Lokalny napis") == "Wybierz trasę do śledzenia",
          "Host translation takes precedence over a local fallback");
   var updateMenu = updateButton.ContextMenuStrip;
   Assert(updateMenu.Items[0].Text == "Sprawdzaj aktualizacje automatycznie", "Extension-specific menu item uses the Polish fallback");

   var previousCulture = System.Globalization.CultureInfo.CurrentCulture;
   try
   {
    System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("pl-PL");
    Call(tracker, "ApplyCommander", 21, true);
    Call(tracker, "LoadRoute", "Alpha", -1);
    SetField(tracker, "routecontrolsettings", "showdeviation");
    Call(tracker, "DrawRoute", (object)null);
    Assert(RenderStateText(Field(tracker, "routeRender")) == "Brak informacji o układzie", "Missing position has a Polish prompt");

    AssertDisplayedTarget(tracker, 0, 0, "Sol", "Next");
    AssertDisplayedTarget(tracker, 4, 3, "Intermediate system", "Next");
    string routeText = RenderStateText(Field(tracker, "routeRender"));
    Assert(routeText.Contains("Alpha: punkty trasy: 3, 20,0 lat świetlnych -> End, Pozostało 16,7 lat świetlnych"),
           "Route summary uses Polish wording, a localized number and consistent spacing: " + routeText);
    Assert(routeText.Contains("Next (Pkt. Naw. 2), Odstępstwo 3,0 lat świetlnych"),
           "Waypoint and deviation reuse the host's translations: " + routeText);

    SetField(tracker, "bodies_found", 7);
    Assert(DrawTranslatedText(tracker, "DrawTitle", "extPictureBoxTitle").EndsWith("7 wykrytych ciał niebieskich."),
           "Partial scan uses the native translation key");
    SetField(tracker, "all_found", true);
    Assert(DrawTranslatedText(tracker, "DrawTitle", "extPictureBoxTitle").EndsWith("Ukończono skan układu: 7 znalezionych ciał niebieskich."),
           "Completed scan uses the native wording with one separator and period");

    TargetClass.SetTargetOnSystem("End", 4, 8, 0);
    Assert(DrawTranslatedText(tracker, "DrawTarget", "extPictureBoxTarget") == "Cel: End 5,0 lat świetlnych",
           "Target and distance are translated and the system name is preserved");
    SetField(tracker, "cur_sys", null);
    Assert(DrawTranslatedText(tracker, "DrawTarget", "extPictureBoxTarget") == "Brak informacji o bieżącym układzie",
           "A set target without a current position has a Polish prompt");
   }
   finally
   {
    TargetClass.ClearTarget();
    System.Globalization.CultureInfo.CurrentCulture = previousCulture;
   }
  }

  if (File.Exists(Path.Combine(hostDirectory, "deutsch-de.tlf")))
  {
   Assert(translator.LoadTranslation("deutsch-de", culture, folders, 0), "Load the host's German translations");
   Assert(RouteTrackerCommander.TrackerTranslation.Localize("No System Info", "Brak informacji o układzie") == "No System Info",
          "The local Polish fallback does not affect a different host language");
  }
  translator.LoadTranslation("None", culture, folders, 0);
  using (var tracker = new CommanderRouteTracker())
  {
   var tooltips = (System.Windows.Forms.ToolTip)Field(tracker, "toolTip");
   Assert(tooltips.GetToolTip((System.Windows.Forms.Control)Field(tracker, "extButtonSetRoute")) == "Select route to follow",
          "English uses the matching untranslated prompt");
   Assert(RouteTrackerCommander.TrackerTranslation.PanelTitle == "Route Tracker — Commander", "English restores the panel title");
   Assert(RouteTrackerCommander.TrackerTranslation.Localize("No System Info", "Brak informacji o układzie") == "No System Info",
          "English uses the original message with no active dictionary");
  }
 }

 static string DrawTranslatedText(CommanderRouteTracker tracker, string method, string boxName)
 {
  var box = (Control)Field(tracker, boxName);
  box.Visible = true;
  Call(tracker, method);
  var rendered = (System.Collections.IDictionary)Field(tracker, "textRenders");
  return RenderStateText(rendered[box]);
 }

 static string RenderStateText(object state)
 {
  return (string)state.GetType().GetField("Text", hidden).GetValue(state);
 }
}
