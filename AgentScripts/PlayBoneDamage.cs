using System;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;

public static class PlayBoneDamage
{
    public static async Task<string> Main()
    {
        var load = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Bowling");
        while (!load.isDone) await Task.Delay(20);
        await Task.Delay(80);
        var game = UnityEngine.Object.FindAnyObjectByType<StuntBowling>();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Type type = typeof(StuntBowling);
        object Field(string name) => type.GetField(name, flags).GetValue(game);
        void Run(string name, params object[] args) => type.GetMethod(name, flags).Invoke(game, args);
        void Check(bool value, string message) { if (!value) throw new Exception(message); }
        Run("Launch", 1f);
        var contacts = UnityEngine.Object.FindObjectsByType<StuntBoneContact>(FindObjectsSortMode.None);
        Check(contacts.Length == 11, "All 11 ragdoll bodies need contacts");
        var torso = Array.Find(contacts, c => c.name == "spine_02");
        var torsoBody = torso.GetComponent<Rigidbody>();
        var contactType = typeof(StuntBoneContact);
        Vector3 front = torso.transform.TransformDirection((Vector3)contactType.GetField("TorsoFront", flags).GetValue(torso));
        Check(front.magnitude > .9f, "Torso front direction missing");
        string Region(Vector3 point) => (string)contactType.GetMethod("RegionAt", flags).Invoke(torso, new object[]{point});
        Check(Region(torsoBody.worldCenterOfMass + front * .15f) == "spine_02", "Front impact must report ribs");
        Check(Region(torsoBody.worldCenterOfMass - front * .15f) == "spine", "Back impact must report spine");
        Check(Resources.Load<Texture2D>("BoneDamage/Spine"), "Spine animation asset missing");
        var floor = (BoxCollider)Field("runwayFloor");
        var chest = contacts[0].transform.position;
        Vector3 target = floor.bounds.center + new Vector3(0f, floor.bounds.extents.y + 3f, 0f);
        Vector3 offset = target - chest;
        foreach (var contact in contacts)
        {
            var body = contact.GetComponent<Rigidbody>();
            body.position += offset;
            body.linearVelocity = Vector3.down * 25f;
            body.angularVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();
        object damage = Field("boneDamage");
        Type damageType = damage.GetType();
        T Read<T>(string name) => (T)damageType.GetProperty(name, flags).GetValue(damage);
        for (int i = 0; i < 30 && Read<int>("Count") == 0; i++) await Task.Delay(100);
        Check(Read<int>("Count") > 0, "Real floor collision did not fracture any region");
        for (int i = 0; i < 30 && Read<float>("Remaining") <= 0f; i++) await Task.Delay(20);
        Check(Time.timeScale < .3f, "Collision did not enter slow motion");
        Run("FinishShot");
        Check(Field("phase").ToString() == "Flying", "Result cut off a queued fracture animation");
        Run("ToggleMenu");
        float remaining = Read<float>("Remaining");
        await Task.Delay(250);
        Check(Time.timeScale == 0f && Read<float>("Remaining") == remaining, "Pause failed to freeze fracture timer");
        Run("ToggleMenu");
        Check(Time.timeScale < .3f, "Resume lost slow motion");
        for (int i = 0; i < 65 && Time.timeScale < .9f; i++) await Task.Delay(100);
        Check(Time.timeScale == 1f, "Slow motion did not restore normal time");
        int count = Read<int>("Count");
        Run("FinishShot");
        Check(Read<int>("Count") == count && Read<int>("Active") == -1, "Result lost damage or retained presentation");
        Check(Time.timeScale == 1f, "Finish did not restore time");
        return $"PASS: 11 collision listeners, front/back spine-rib mapping, round-end queue guard, real hard landing fractured {count} regions, slow motion, pause/resume, time restoration and result persistence";
    }
}
