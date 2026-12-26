using System;
using System.Reflection;
using UnityEngine;

// Run with: unity command script run --file AgentScripts/CheckBoneDamage.cs
public static class CheckBoneDamage
{
    public static string Main()
    {
        Type type = typeof(StuntBowling).Assembly.GetType("StuntBoneDamage");
        const BindingFlags f = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
        object damage = Activator.CreateInstance(type,true);
        object Call(string name,params object[] args)=>type.GetMethod(name,f).Invoke(damage,args);
        T Read<T>(string name)=>(T)type.GetProperty(name,f).GetValue(damage);
        void Check(bool pass,string message){if(!pass)throw new Exception(message);}
        bool Hit(string bone,float speed=30f,float impulse=10f)=>(bool)Call("Record",bone,speed,impulse,Vector3.one);
        bool Tick(float delta)=>(bool)Call("Tick",delta);
        void Fresh()=>damage=Activator.CreateInstance(type,true);
        float collect=(float)type.GetField("CollectSeconds",f).GetRawConstantValue();
        float duration=(float)type.GetField("Duration",f).GetRawConstantValue();
        Check(!Hit("head",9f,20f)&&!Hit("head",30f,1f),"Soft/glancing impact fractured");
        Check(!Hit("unknown")&&!Hit("head",float.NaN)&&!Hit("head",float.PositiveInfinity),"Invalid impact fractured");
        Check(Hit("head",10f,3.5f)&&!Hit("head",50f,50f),"Threshold or duplicate handling failed");
        Hit("calf_r",80f);
        Check(!Tick(0f)&&Read<int>("Active")==-1,"Collection window missing");
        Check(Tick(collect+.001f)&&Read<int>("Active")==0,"Head did not beat stronger limb or sequence did not request audio");
        Check(!Tick(0f)&&Read<float>("Progress")==0f,"Paused timer advanced or audio repeated");
        Check((bool)Call("IsBroken",10),"Suppressed leg missing from map");
        Tick(duration+.01f);
        Check(!Read<bool>("HasPresentation"),"Limb shown after core");
        Tick(.5f);Hit("lowerarm_l",90f);
        Check(!Read<bool>("HasPresentation"),"Later limb replaced core highlights");

        Fresh();Hit("calf_r",30f);Hit("lowerarm_l",40f);Hit("upperarm_r",50f);
        Check(Tick(collect+.001f)&&Read<int>("Active")==5,"Strongest limb should open sequence");
        Check(!Tick(duration+.01f)&&Read<int>("Active")==4,"Second limb missing or repeated audio");
        Tick(duration+.01f);
        Check(!Read<bool>("HasPresentation")&&Read<int>("Count")==3,"More than two limb animations or map lost damage");
        Hit("calf_l");Check(!Read<bool>("HasPresentation"),"Immediate post-sequence bounce started extra animations");
        Tick(.5f);Hit("thigh_l");
        Check(Tick(collect+.001f),"Separate impact after quiet period should start new audio sequence");

        Fresh();Hit("calf_l",80f);Check(Tick(collect+.001f),"Limb sequence missing");
        Hit("spine",13f);
        Check(!Tick(0f)&&Read<int>("Active")==11,"Later spine should replace limb without extra audio");
        Hit("spine_02",90f);Hit("pelvis",25f);Hit("head",15f);Hit("upperarm_r",100f);
        Tick(duration+.01f);
        Check(!Read<bool>("HasPresentation")&&Read<int>("Count")==6,"Preemption exceeded two-animation cap or lost map fractures");

        Fresh();Hit("head",15f);Hit("pelvis",25f);Hit("spine",13f);Hit("spine_02",90f);Hit("calf_l",100f);
        Check(Tick(collect+.001f)&&Read<int>("Active")==2,"Highest-priority strongest core should play first");
        Check(!Tick(duration+.01f)&&Read<int>("Active")==0,"Second core priority incorrect or audio repeated");
        Tick(duration+.01f);
        Check(!Read<bool>("HasPresentation")&&Read<int>("Count")==5,"Four core animations still play instead of two");

        Fresh();Hit("spine",20f);Hit("spine_02",90f);Hit("calf_l",100f);
        Check(Tick(collect+.001f)&&Read<int>("Active")==11,"Spine must outrank ribs");
        Check(!Tick(duration+.01f)&&Read<int>("Active")==1,"Ribs must follow spine, without a second sound request");
        Tick(duration+.01f);Check(!Read<bool>("HasPresentation"),"Leg followed spine/ribs sequence");
        Call("EndPresentation");
        Check(Read<int>("Count")==3&&!Read<bool>("HasPresentation"),"End lost map or left pending animations");
        Fresh();
        string[] bones=(string[])type.GetField("Bones",f).GetValue(null);
        foreach(string bone in bones)Hit(bone);
        Check(Read<int>("Count")==12,"Full map count wrong");
        Call("EndPresentation");Tick(0f);
        Check(Read<int>("Active")==-1&&!Read<bool>("HasPresentation"),"End did not clear queue");
        Fresh();Check(Read<int>("Count")==0,"New round retained damage");
        return "PASS: two animations maximum per sequence, core priority, limb fallback, preemption, one audio trigger, bounce cooldown, separate impacts, complete map and reset";
    }
}
