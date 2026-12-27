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
        public string AccountId => id;
        public string PlayerName => "TEST PLAYER";
        public int reads, writes;
        public int matches;
        public bool waitForCancel, fail;
        public Task RestoreAsync() => Task.CompletedTask;
        public async Task SignInAsync(CancellationToken cancel) { if(waitForCancel)await Task.Delay(-1,cancel);id="account-one"; }
        public Task SignOutAsync() { id=null;return Task.CompletedTask; }
        public Task<StuntLeaderboardPage> ReadAsync(string board,int offset,int limit)
        {
            if(fail)throw new Exception("Offline fixture");
            reads++;var page=new StuntLeaderboardPage{total=20};
            for(int i=offset;i<Math.Min(offset+limit,20);i++)page.rows.Add(new StuntLeaderboardRow{rank=i+1,playerId="other",name=i==0?"<size=999>DISPLAY NAME</size>":"Player "+(i+1),score=1000-i*10});
            return Task.FromResult(page);
        }
        public Task<StuntLeaderboardPage> ReadAroundAsync(string board,int neighbours,string playerId) => ReadAsync(board,0,11);
        public Task SubmitAsync(string board,double score,string player) { if(fail)throw new Exception("Offline fixture");if(player==id){writes++;if(board.EndsWith("_match"))matches++;}return Task.CompletedTask; }
    }
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    public static async Task<string> Main()
    {
        int consent=PlayerPrefs.GetInt("Crashout.OnlineConsent",-1);
        try
        {
            var fake=new Backend();var online=new StuntOnline(true,fake);
            Check((await online.ReadAsync(StuntMenu.Stunt.Football,StuntLeaderboardMetric.Round,0)).rows.Count==8&&fake.reads==1,"Guests cannot browse");
            fake.fail=true;Check(await online.ReadAsync(StuntMenu.Stunt.Football,StuntLeaderboardMetric.Round,0)==null&&!string.IsNullOrEmpty(online.Message),"Offline reads did not explain failure");fake.fail=false;
            await online.SubmitRoundAsync(StuntMenu.Stunt.LongJump,500,200,1500,null,null);Check(fake.writes==0,"Guest score uploaded");
            Check(await online.SignInAsync()&&online.CanSubmit,"Account sign-in failed");
            await online.SubmitRoundAsync(StuntMenu.Stunt.LongJump,500,200,1500,online.PlayerId,online.PlayerId);Check(fake.writes==2,"Jump and match not submitted");
            await online.SubmitRoundAsync(StuntMenu.Stunt.LongJump,500,200,1500,online.PlayerId,null);Check(fake.writes==3,"Guest rounds entered a full-match board");
            await online.SubmitRoundAsync(StuntMenu.Stunt.Football,500,0,1500,null,null);Check(fake.writes==3,"Pre-login score uploaded retroactively");
            await online.SubmitRoundAsync(StuntMenu.Stunt.Football,float.NaN,0,null,online.PlayerId,online.PlayerId);Check(fake.writes==3,"Invalid score uploaded");
            fake.fail=true;await online.SubmitRoundAsync(StuntMenu.Stunt.Football,500,0,null,online.PlayerId,online.PlayerId);Check(fake.writes==3&&online.Message.Contains("local record"),"Failed upload did not preserve local-only fallback");fake.fail=false;
            fake.id="account-two";await online.SubmitRoundAsync(StuntMenu.Stunt.Football,500,0,null,"account-one","account-one");Check(fake.writes==3,"Score crossed accounts");
            await online.SignOutAsync();Check(!online.CanSubmit,"Sign-out still allows submission");
            fake.waitForCancel=true;var login=online.SignInAsync();online.CancelSignIn();Check(!await login&&!online.CanSubmit,"Canceled sign-in granted global submission");
            var disabled=new StuntOnline(false,null);Check(await disabled.ReadAsync(StuntMenu.Stunt.Football,StuntLeaderboardMetric.Round,0)==null&&!await disabled.SignInAsync(),"Unconfigured services fabricated availability");
            bool rejected=false;try{StuntOnline.BoardId(StuntMenu.Stunt.FreeFall,StuntLeaderboardMetric.Round);}catch(ArgumentOutOfRangeException){rejected=true;}Check(rejected,"Hidden prototype has a release leaderboard");
            return "PASS: guest reads, auth-only submissions, separate records, no retroactive uploads, match eligibility, invalid scores, account changes, cancellation, sign-out, unconfigured state";
        }
        finally{if(consent<0)PlayerPrefs.DeleteKey("Crashout.OnlineConsent");else PlayerPrefs.SetInt("Crashout.OnlineConsent",consent);PlayerPrefs.Save();}
    }
    public static async Task<string> Menu()
    {
        var field=typeof(StuntOnline).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic);var previous=field.GetValue(null);
        try
        {
            field.SetValue(null,new StuntOnline(false,null));
            var load=SceneManager.LoadSceneAsync("MainMenu");while(!load.isDone)await Task.Delay(20);await Task.Delay(150);
            Button Button(string name)=>UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name==name);
            Check(Button("CONTINUE AS GUEST")!=null,"Startup sign-in choice missing");Button("CONTINUE AS GUEST").onClick.Invoke();await Task.Delay(50);
            Check(GameObject.Find("Stunt cards").transform.childCount==6,"Prototype is not hidden");
            Button("LEADERBOARD").onClick.Invoke();await Task.Delay(50);
            Check(Button("SIGN IN")!=null&&Button("REFRESH")!=null,"Guest leaderboard is blocked by auth");
            Check(UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None).Any(t=>t.text.Contains("not available yet")),"Unconfigured state missing");
            Button("SIGN IN").onClick.Invoke();await Task.Delay(20);Button("CONTINUE AS GUEST").onClick.Invoke();await Task.Delay(20);
            Check(Button("REFRESH")!=null,"Cancel did not return to leaderboard");Button("< BACK").onClick.Invoke();await Task.Delay(20);
            Check(GameObject.Find("Stunt cards")!=null,"Leaderboard back navigation failed");
            return "PASS: startup auth prompt, decline, six visible stunts, guest leaderboard, honest unavailable state, sign-in return and back navigation";
        }
        finally{field.SetValue(null,previous);}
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
            await online.SignInAsync();
            for(int scenario=0;scenario<2;scenario++)
            {
                if(scenario==1)await online.SignOutAsync();
                var load=SceneManager.LoadSceneAsync("Football");while(!load.isDone)await Task.Delay(20);await Task.Delay(120);
                for(int round=1;round<=3;round++)
                {
                    var game=UnityEngine.Object.FindAnyObjectByType<StuntBowling>();var type=typeof(StuntBowling);
                    var phase=type.GetField("phase",F);phase.SetValue(game,Enum.Parse(phase.FieldType,"Flying"));
                    var football=(FootballCourse)type.GetField("football",F).GetValue(game);typeof(FootballCourse).GetProperty("Points").SetValue(football,100);
                    type.GetMethod("FinishShot",F).Invoke(game,null);
                    Check((type.GetField("resultLeaderboard",F).GetValue(game)!=null)==(scenario==0||round>1),"Automatic result popup eligibility incorrect");
                    int count=backend.writes;type.GetMethod("FinishShot",F).Invoke(game,null);Check(backend.writes==count,"Duplicate FinishShot uploaded twice");
                    if(round<3)
                    {
                        if(scenario==1&&round==1)await online.SignInAsync();
                        type.GetMethod("AdvanceRound",F).Invoke(game,null);await Task.Delay(160);
                    }
                }
                Check(backend.writes==(scenario==0?4:6)&&backend.matches==1,"Actual round carry submitted an ineligible match or lost a signed-in round");
            }
            SceneManager.LoadScene("MainMenu");await Task.Delay(100);
            return "PASS: real FinishShot submits signed-in rounds and eligible match once; guest first round excludes full match after sign-in; local records preserved";
        }
        finally
        {
            onlineField.SetValue(null,previous);recordsField.SetValue(null,previousRecords);
            if(consent<0)PlayerPrefs.DeleteKey("Crashout.OnlineConsent");else PlayerPrefs.SetInt("Crashout.OnlineConsent",consent);PlayerPrefs.Save();
            if(System.IO.Directory.Exists(folder))System.IO.Directory.Delete(folder,true);
        }
    }
    public static async Task<string> Preview(bool populated=false)
    {
        var field=typeof(StuntOnline).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic);
        field.SetValue(null,populated?new StuntOnline(true,new Backend()){PromptHandled=true}:new StuntOnline(false,null));
        var load=SceneManager.LoadSceneAsync("MainMenu");while(!load.isDone)await Task.Delay(20);await Task.Delay(100);
        if(populated)UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name=="LEADERBOARD").onClick.Invoke();
        return populated?"Test data preview only, not live rankings":"Startup prompt preview";
    }
}
