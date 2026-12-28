using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class CheckStuntOnline
{
    sealed class Backend : IStuntOnlineBackend
    {
        public string id;
        public string PlayerId => id;
        public bool IsLinked { get; private set; }
        public string PlayerName { get; private set; } = "Guest-TestFox";
        public int reads, writes, matches, accountCalls;
        public bool waitForCancel, fail, existingAccount, failAfterLink;
        int guests;
        public Task RestoreAsync() { if(fail)throw new Exception("Offline fixture");id??="guest-"+(++guests);return Task.CompletedTask; }
        public async Task SignInAsync(CancellationToken cancel)
        {
            accountCalls++;
            if(waitForCancel)await Task.Delay(-1,cancel);
            await RestoreAsync();if(existingAccount)id="existing-account";IsLinked=true;
            if(failAfterLink)throw new Exception("Profile details unavailable after successful link");
        }
        public Task SignOutAsync(){accountCalls++;IsLinked=false;id="guest-"+(++guests);PlayerName="Guest-TestFox";return Task.CompletedTask;}
        public Task RenameAsync(string name){accountCalls++;PlayerName=name+"#12345";return Task.CompletedTask;}
        public Task<StuntLeaderboardPage> ReadAsync(string board,int offset,int limit)
        {
            if(fail)throw new Exception("Offline fixture");reads++;
            var page=new StuntLeaderboardPage{total=20};
            for(int i=offset;i<Math.Min(offset+limit,20);i++)page.rows.Add(new StuntLeaderboardRow{rank=i+1,playerId="other-"+i,name=i==0?"<size=999>DISPLAY NAME</size>":"Player "+(i+1),score=1000-i*10});
            return Task.FromResult(page);
        }
        public Task<StuntLeaderboardPage> ReadAroundAsync(string board,int neighbours,string player)=>ReadAsync(board,0,neighbours*2+1);
        public Task SubmitAsync(string board,double score,string player)
        {if(fail)throw new Exception("Offline fixture");if(player==id){writes++;if(board.EndsWith("_match"))matches++;}return Task.CompletedTask;}
    }
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    static void RestoreConsent(int previous)
    {if(previous<0)PlayerPrefs.DeleteKey("Crashout.OnlineConsent");else PlayerPrefs.SetInt("Crashout.OnlineConsent",previous);PlayerPrefs.Save();}
    public static async Task<string> Main()
    {
        int consent=PlayerPrefs.GetInt("Crashout.OnlineConsent",-1);
        try
        {
            var fake=new Backend();var online=new StuntOnline(true,fake);await online.RestoreAsync();
            string guest=online.PlayerId,name=online.PlayerName;Check(online.CanSubmit&&!online.IsSignedIn,"Guest session cannot submit");
            await online.RestoreAsync();Check(online.PlayerId==guest&&online.PlayerName==name,"Guest identity/name changed across restoration");
            await online.SubmitRoundAsync(StuntMenu.Stunt.LongJump,500,200,1500,guest,guest);Check(fake.writes==2,"Guest jump and match were not submitted");
            Check((await online.ReadAsync(StuntMenu.Stunt.Football,StuntLeaderboardMetric.Round,0)).rows.Count==8,"Guest browsing failed");
            int version=online.IdentityVersion;Check(await online.SignInAsync()&&online.IsSignedIn&&online.PlayerId==guest&&online.IdentityVersion==version,"Linking replaced the guest identity");
            Check(await online.RenameAsync("CrashChampion")&&online.PlayerName.StartsWith("CrashChampion")&&online.PlayerId==guest,"Renaming changed player identity");
            Check(!await online.RenameAsync("bad name")&&!await online.RenameAsync("<b>name</b>"),"Invalid public name accepted");
            await online.SubmitRoundAsync(StuntMenu.Stunt.LongJump,500,200,1500,guest,null);Check(fake.writes==3,"Ineligible match was submitted");
            await online.SubmitRoundAsync(StuntMenu.Stunt.Football,500,0,1500,null,null);Check(fake.writes==3,"Offline records uploaded retroactively");
            await online.SubmitRoundAsync(StuntMenu.Stunt.Football,float.NaN,0,null,guest,guest);Check(fake.writes==3,"Invalid score uploaded");
            fake.fail=true;await online.SubmitRoundAsync(StuntMenu.Stunt.Football,500,0,null,guest,guest);Check(fake.writes==3&&online.Message=="Global score couldn't be sent.","Failed upload message missing or claims a local save");fake.fail=false;
            await online.SignOutAsync();Check(!online.IsSignedIn&&online.CanSubmit&&online.PlayerId!=guest&&online.IdentityVersion>version,"Sign-out did not switch to a guest");
            await online.SubmitRoundAsync(StuntMenu.Stunt.Football,500,0,null,guest,guest);Check(fake.writes==3,"Score crossed identities");
            fake.waitForCancel=true;var login=online.SignInAsync();online.CancelSignIn();Check(!await login&&!online.IsSignedIn&&online.CanSubmit,"Canceled login disabled guest submissions");fake.waitForCancel=false;
            fake.existingAccount=true;fake.failAfterLink=true;Check(await online.SignInAsync()&&online.PlayerId=="existing-account"&&online.Message.Contains("guest profile"),"Existing account switch hid separate guest records");
            var disabled=new StuntOnline(false,null);Check(await disabled.ReadAsync(StuntMenu.Stunt.Football,StuntLeaderboardMetric.Round,0)==null&&!await disabled.SignInAsync()&&!disabled.CanSubmit,"Unconfigured services fabricated availability");
            Check(disabled.PlayerName==new StuntOnline(false,null).PlayerName,"Offline guest name isn't persistent");
            return "PASS: guest submissions, stable identity/name, linked identity preserved, public rename, logout to guest, cancellation, offline fallback, identity gates and existing-account notice";
        }
        finally{RestoreConsent(consent);}
    }
    public static async Task<string> GuestOnly()
    {
        var field=typeof(StuntOnline).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic);var previous=field.GetValue(null);
        try
        {
            var settings=UnityEngine.Resources.Load<StuntOnlineSettings>("StuntOnlineSettings");
            Check(settings&&!settings.allowAccountSignIn,"Release asset enables deferred sign-in");
            var backend=new Backend();
            var online=new StuntOnline(true,backend,false){PromptHandled=true};await online.RestoreAsync();
            string id=online.PlayerId;Check(online.CanSubmit&&!online.IsSignedIn,"Guest-only release cannot submit");
            Check(!await online.SignInAsync()&&!await online.RenameAsync("Champion"),"Deferred account actions succeeded");
            await online.SignOutAsync();Check(backend.accountCalls==0&&online.PlayerId==id,"Blocked account actions changed guest identity");
            Check(await online.SubmitRoundAsync(StuntMenu.Stunt.Football,100,0,null,id,id)&&backend.writes==1,"Guest-only submission blocked");
            for(int cachedLinked=0;cachedLinked<2;cachedLinked++)
            {
                if(cachedLinked==1)await backend.SignInAsync(CancellationToken.None);
                field.SetValue(null,online);
                var load=SceneManager.LoadSceneAsync("MainMenu");while(!load.isDone)await Task.Delay(20);await Task.Delay(100);
                Button Button(string name)=>UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name==name);
                Button("ACCOUNT").onClick.Invoke();await Task.Delay(20);
                string[] forbidden={"SIGN IN","SIGN OUT","SAVE NAME","CANCEL SIGN-IN"};
                Check(!UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Any(b=>forbidden.Contains(b.name)),"Release popup exposes deferred account controls");
                Check(UnityEngine.Object.FindAnyObjectByType<TMPro.TMP_InputField>()==null,"Release popup exposes name editor");
                Check(UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None).Any(t=>t.text==online.PlayerName),"Guest info missing");
                Check(online.PlayerId==id&&!online.IsSignedIn,"Release discarded or exposed cached identity");
                Button("BACK").onClick.Invoke();await Task.Delay(20);Check(Button("ACCOUNT")!=null,"Guest popup back navigation failed");
            }
            return "PASS: release flag off, account APIs blocked, guest identity/submission retained, info-only popup, no name editor/login/logout, cached identities preserved";
        }
        finally{field.SetValue(null,previous);}
    }
    public static async Task<string> Menu()
    {
        var field=typeof(StuntOnline).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic);var previous=field.GetValue(null);
        int consent=PlayerPrefs.GetInt("Crashout.OnlineConsent",-1);
        int driver=PlayerPrefs.GetInt(StuntLoadout.DriverKey,-1),car=PlayerPrefs.GetInt(StuntLoadout.CarKey,-1);
        PlayerPrefs.SetInt(StuntLoadout.DriverKey,0);PlayerPrefs.SetInt(StuntLoadout.CarKey,0);
        try
        {
            var backend=new Backend();var online=new StuntOnline(true,backend);field.SetValue(null,online);
            var load=SceneManager.LoadSceneAsync("MainMenu");while(!load.isDone)await Task.Delay(20);await Task.Delay(200);
            Button Button(string name)=>UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name==name);
            Check(GameObject.Find("Stunt cards").transform.childCount==6,"Startup unexpectedly forced a login popup");
            Check(!UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None).Any(t=>t.text=="3 ROUNDS"),"Old round badge remains");
            Check(((RectTransform)Button("ACCOUNT").transform).anchoredPosition.x>600,"Account button isn't in the top right");
            Button("ACCOUNT").onClick.Invoke();await Task.Delay(20);Check(Button("SIGN IN")!=null,"Guest account popup lacks sign-in");
            Check(UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None).Any(t=>t.text==online.PlayerName),"Account popup omits guest name");
            Button("BACK").onClick.Invoke();await Task.Delay(20);Check(GameObject.Find("Stunt cards")!=null,"Account popup did not return to the picker");
            await online.SignInAsync();Button("ACCOUNT").onClick.Invoke();await Task.Delay(20);
            Check(Button("SIGN OUT")!=null&&Button("SAVE NAME")!=null&&UnityEngine.Object.FindAnyObjectByType<TMPro.TMP_InputField>()!=null,"Linked account details or name editor missing");
            UnityEngine.Object.FindAnyObjectByType<TMPro.TMP_InputField>().text="MenuChampion";Button("SAVE NAME").onClick.Invoke();await Task.Delay(30);Check(online.PlayerName.StartsWith("MenuChampion"),"Name editor did not save");
            Button("SIGN OUT").onClick.Invoke();await Task.Delay(30);Check(Button("SIGN IN")!=null&&online.CanSubmit,"Signing out did not restore guest account UI");
            Button("BACK").onClick.Invoke();await Task.Delay(20);Button("LEADERBOARD").onClick.Invoke();await Task.Delay(50);Button("ACCOUNT").onClick.Invoke();await Task.Delay(20);Button("BACK").onClick.Invoke();await Task.Delay(20);
            Check(Button("REFRESH")!=null,"Account popup didn't return to leaderboard");
            return "PASS: no mandatory login, top-right Account replaces rounds, guest name/sign-in, linked profile/name editor, logout to guest, picker and leaderboard return paths";
        }
        finally
        {
            field.SetValue(null,previous);RestoreConsent(consent);
            if(driver<0)PlayerPrefs.DeleteKey(StuntLoadout.DriverKey);else PlayerPrefs.SetInt(StuntLoadout.DriverKey,driver);
            if(car<0)PlayerPrefs.DeleteKey(StuntLoadout.CarKey);else PlayerPrefs.SetInt(StuntLoadout.CarKey,car);
            PlayerPrefs.Save();
        }
    }
    public static async Task<string> Rounds()
    {
        const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        var onlineField=typeof(StuntOnline).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic);var previous=onlineField.GetValue(null);
        var recordsField=typeof(StuntRecords).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic);var previousRecords=recordsField.GetValue(null);
        string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"crashout-online-check-"+Guid.NewGuid().ToString("N"));
        int consent=PlayerPrefs.GetInt("Crashout.OnlineConsent",-1);
        try
        {
            var backend=new Backend();var online=new StuntOnline(true,backend){PromptHandled=true};onlineField.SetValue(null,online);
            recordsField.SetValue(null,new StuntRecords(System.IO.Path.Combine(folder,"records.json")));
            await online.RestoreAsync();
            for(int scenario=0;scenario<4;scenario++)
            {
                if(scenario>0)await online.SignOutAsync();
                if(scenario==3)backend.id=null;
                int before=backend.writes,matches=backend.matches;
                var load=SceneManager.LoadSceneAsync("Football");while(!load.isDone)await Task.Delay(20);await Task.Delay(120);
                for(int round=1;round<=3;round++)
                {
                    if(scenario==3&&round==1)await online.RestoreAsync();
                    var game=UnityEngine.Object.FindAnyObjectByType<StuntBowling>();var type=typeof(StuntBowling);
                    var phase=type.GetField("phase",F);phase.SetValue(game,Enum.Parse(phase.FieldType,"Flying"));
                    var football=(FootballCourse)type.GetField("football",F).GetValue(game);typeof(FootballCourse).GetProperty("Points").SetValue(football,100);
                    type.GetMethod("FinishShot",F).Invoke(game,null);
                    Check(type.GetField("resultLeaderboard",F).GetValue(game)!=null,"Guest/signed-in result popup missing");
                    int count=backend.writes;type.GetMethod("FinishShot",F).Invoke(game,null);Check(backend.writes==count,"Duplicate FinishShot uploaded twice");
                    if(round<3)
                    {
                        if(round==1&&(scenario==1||scenario==2)){backend.existingAccount=scenario==2;await online.SignInAsync();}
                        type.GetMethod("HandleRankingChoice",F).Invoke(game,new object[]{BowlingHud.RankingChoice.Play});await Task.Delay(160);
                    }
                }
                Check(backend.writes-before==(scenario==2?3:4)&&backend.matches-matches==(scenario==2?0:1),"Guest/linked/account-switch/late-session match eligibility failed");
            }
            SceneManager.LoadScene("MainMenu");await Task.Delay(100);
            return "PASS: guest rounds and match, linking preserves full match, account switch excludes mixed match, late initial session binds correctly, duplicate results don't resubmit";
        }
        finally
        {
            onlineField.SetValue(null,previous);recordsField.SetValue(null,previousRecords);RestoreConsent(consent);
            if(System.IO.Directory.Exists(folder))System.IO.Directory.Delete(folder,true);
        }
    }
    public static async Task<string> Preview(bool signedIn=false,bool guestOnly=false)
    {
        var backend=new Backend();var online=new StuntOnline(true,backend,!guestOnly){PromptHandled=true};await online.RestoreAsync();
        int consent=PlayerPrefs.GetInt("Crashout.OnlineConsent",-1);
        if(signedIn)await online.SignInAsync();RestoreConsent(consent);
        typeof(StuntOnline).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,online);
        var load=SceneManager.LoadSceneAsync("MainMenu");while(!load.isDone)await Task.Delay(20);await Task.Delay(100);
        return "Editor-only "+(signedIn?"linked":"guest")+" account preview";
    }
}
