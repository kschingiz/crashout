using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Reflection;

public static class CheckPersonalLeaderboard
{
    sealed class Backend : IStuntOnlineBackend
    {
        public string PlayerId { get; private set; }
        public bool IsLinked { get; private set; }
        public string PlayerName => "TEST SKYDIVER";
        public int rank=500, total=800, reads;
        public bool fail, missing;
        public Dictionary<string,double> best=new();
        public Task RestoreAsync()=>Task.CompletedTask;
        public Task SignInAsync(CancellationToken cancel){PlayerId="me";IsLinked=true;return Task.CompletedTask;}
        public Task SignOutAsync(){PlayerId=null;IsLinked=false;return Task.CompletedTask;}
        public Task RenameAsync(string name)=>Task.CompletedTask;
        public Task SubmitAsync(string board,double score,string player)
        {string key=board+":"+player;best[key]=Math.Max(best.TryGetValue(key,out var old)?old:0,score);return Task.CompletedTask;}
        StuntLeaderboardPage Page(int first,int last)
        {
            if(fail)throw new Exception("Offline fixture");reads++;
            var page=new StuntLeaderboardPage{total=total};
            for(int i=Math.Max(1,first);i<=Math.Min(total,last);i++)
                page.rows.Add(new StuntLeaderboardRow{rank=i,playerId=i==rank?"me":"p"+i,name=i==rank?PlayerName:"Player "+i,score=10000-i});
            return page;
        }
        public Task<StuntLeaderboardPage> ReadAsync(string board,int offset,int limit)=>Task.FromResult(Page(offset+1,offset+limit));
        public Task<StuntLeaderboardPage> ReadAroundAsync(string board,int neighbours,string player)=>Task.FromResult(missing?new StuntLeaderboardPage():Page(rank-neighbours,rank+neighbours));
    }
    static void Check(bool value,string message){if(!value)throw new Exception(message);}
    public static async Task<string> Main()
    {
        int consent=PlayerPrefs.GetInt("Crashout.OnlineConsent",-1);
        try
        {
            var backend=new Backend();var online=new StuntOnline(true,backend);await online.SignInAsync();
            foreach(int rank in new[]{1,2,3,4,5,6,7,500,799,800})
            {
                backend.rank=rank;
                var page=await online.ReadPersonalAsync(StuntMenu.Stunt.LongJump,StuntLeaderboardMetric.Measurement,"me");
                var expected=rank<=7 ? Enumerable.Range(1,10) : rank>=799 ? Enumerable.Range(1,3).Concat(Enumerable.Range(794,7)) : Enumerable.Range(1,3).Concat(Enumerable.Range(497,7));
                Check(page.rows.Count==10,"Rankings did not keep ten rows at #"+rank);
                Check(page.rows.Select(r=>r.rank).SequenceEqual(expected),"Missing top/neighbour rows at #"+rank);
                Check(page.rows.Select(r=>r.playerId).Distinct().Count()==page.rows.Count&&page.rows.Count(r=>r.playerId=="me")==1,"Duplicate player at #"+rank);
            }
            var first=new StuntLeaderboardPage();first.rows.Add(new StuntLeaderboardRow{rank=1,playerId="me",score=500});
            var second=new StuntLeaderboardPage();second.rows.Add(new StuntLeaderboardRow{rank=2,playerId="me",score=400});
            var merged=StuntOnline.CombinePersonal(first,second);Check(merged.rows.Count==1&&merged.rows[0].rank==1,"Lower historical score created another place");
            await online.SubmitRoundAsync(StuntMenu.Stunt.LongJump,600,500,null,"me","me");
            await online.SubmitRoundAsync(StuntMenu.Stunt.LongJump,400,300,null,"me","me");
            Check(backend.best.Count==1&&backend.best.Values.Single()==500,"Personal-best replacement did not keep one highest record");
            var pending=new TaskCompletionSource<bool>();backend.rank=500;int reads=backend.reads;
            var popup=new StuntLeaderboardPopup(online,StuntMenu.Stunt.LongJump,"me",false,pending.Task);
            Check(popup.Loading&&backend.reads==reads,"Rank queried before score submission completed");pending.SetResult(true);await Task.Delay(20);
            Check(!popup.Loading&&popup.Player.rank==500&&popup.Page.rows.Count==10,"#500 popup did not load");
            popup.SelectTab(1);await Task.Delay(20);Check(popup.Tab==1&&!popup.Measurement&&popup.Player.rank==500,"Second record tab failed");
            backend.fail=true;await popup.LoadAsync();Check(!popup.Loading&&popup.Error!=null,"Offline popup did not expose retry state");
            backend.fail=false;backend.missing=true;backend.rank=500;await popup.LoadAsync();Check(popup.Error==null&&popup.Player==null&&popup.Page.rows.Count==10,"Unranked player state incorrect");
            backend.total=4;backend.rank=2;backend.missing=false;await popup.LoadAsync();Check(popup.Page.rows.Count==4&&popup.PreferredHeight==390f,"Small board invented players or changed table height");
            await online.SignOutAsync();Check(await online.ReadPersonalAsync(StuntMenu.Stunt.LongJump,StuntLeaderboardMetric.Measurement,"me")==null,"Signed-out account read personal ranking");
            return "PASS: #1–#7/#500/#799/#800, ten rows, top-five players see #1–#10; remaining players see top three + seven nearby, one best row/player, submission-before-read, two tabs, failure/retry, unranked and signed-out states";
        }
        finally{if(consent<0)PlayerPrefs.DeleteKey("Crashout.OnlineConsent");else PlayerPrefs.SetInt("Crashout.OnlineConsent",consent);PlayerPrefs.Save();}
    }
    public static string Configs()
    {
        var files=System.IO.Directory.GetFiles("Assets/UGS/Leaderboards","*.lb");Check(files.Length==12,"Expected two boards per release stunt");
        foreach(var path in files)
        {
            var asset=AssetDatabase.LoadMainAssetAtPath(path);Check(asset!=null,"Leaderboard config failed to import: "+path);
            var model=asset.GetType().GetProperty("Model").GetValue(asset);var type=model.GetType();
            Check(type.GetProperty("SortOrder").GetValue(model).ToString()=="Desc"&&type.GetProperty("UpdateType").GetValue(model).ToString()=="KeepBest","Config does not keep highest scores: "+path);
            Check((int)type.GetProperty("BucketSize").GetValue(model)==0&&type.GetProperty("ResetConfig").GetValue(model)==null,"Unexpected buckets/reset");
        }
        return "PASS: all 12 leaderboard configurations import as descending/KeepBest with no buckets or resets";
    }
    public static async Task<string> Preview(int rank=500, int round=1)
    {
        var backend=new Backend{rank=rank};var online=new StuntOnline(true,backend){PromptHandled=true};
        int previousConsent=PlayerPrefs.GetInt("Crashout.OnlineConsent",-1);await online.SignInAsync();
        if(previousConsent<0)PlayerPrefs.DeleteKey("Crashout.OnlineConsent");else PlayerPrefs.SetInt("Crashout.OnlineConsent",previousConsent);PlayerPrefs.Save();
        typeof(StuntRecords).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,new StuntRecords(System.IO.Path.GetFullPath("output/leaderboard-review/popup-records.json")));
        typeof(StuntOnline).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,online);
        var load=SceneManager.LoadSceneAsync("LongJump");while(!load.isDone)await Task.Delay(20);await Task.Delay(150);
        var game=UnityEngine.Object.FindAnyObjectByType<StuntBowling>();var type=typeof(StuntBowling);const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Instance;
        type.GetField("round",F).SetValue(game,round);
        var phase=type.GetField("phase",F);phase.SetValue(game,Enum.Parse(phase.FieldType,"Flying"));type.GetField("jumpMetres",F).SetValue(game,386.6f);
        type.GetMethod("FinishShot",F).Invoke(game,null);type.GetField("showResultAt",F).SetValue(game,0f);await Task.Delay(100);
        return "Editor-only fake #"+rank+" preview; actual result popup opened automatically";
    }
}
