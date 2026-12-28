using System;
using System.Threading.Tasks;

public sealed class StuntLeaderboardPopup
{
    readonly StuntOnline online;
    readonly string playerId;
    readonly Task<bool> submission;
    readonly StuntLeaderboardPage[] pages = new StuntLeaderboardPage[2];
    int request;
    public readonly StuntMenu.Stunt Stunt;
    public readonly bool MatchFinished;
    public readonly bool LocalRecordSaved;
    public bool Visible = true;
    public bool Loading { get; private set; }
    public bool SubmissionFailed { get; private set; }
    public int Tab { get; private set; }
    public string Error { get; private set; }
    public string PlayerId => playerId;
    public StuntLeaderboardPage Page => pages[Tab];
    public StuntLeaderboardRow Player => Page?.rows.Find(row => row.playerId == playerId);
    public float PreferredHeight => 390f;
    public bool Measurement => Tab == 0 && StuntOnline.HasMeasurement(Stunt);
    public StuntLeaderboardPopup(StuntOnline online, StuntMenu.Stunt stunt, string playerId, bool matchFinished, Task<bool> submission, bool localRecordSaved = true)
    {
        this.online = online; Stunt = stunt; this.playerId = playerId; MatchFinished = matchFinished; this.submission = submission;
        LocalRecordSaved = localRecordSaved;
        _ = LoadAsync();
    }
    public void SelectTab(int tab)
    {
        if (tab < 0 || tab > 1 || tab == Tab) return;
        Tab = tab; request++; Loading = false; Error = null;
        if (Page == null) _ = LoadAsync();
    }
    public async Task LoadAsync()
    {
        int current = ++request, tab = Tab;
        Loading = true; Error = null;
        try
        {
            // Wait for this result's write so the read reflects the updated personal best.
            SubmissionFailed = !await submission;
            var page = await online.ReadPersonalAsync(Stunt, tab == 0 ? StuntOnline.PrimaryMetric(Stunt) : StuntLeaderboardMetric.Match, playerId);
            if (current != request) return;
            pages[tab] = page;
            if (page == null) Error = online.PlayerId != playerId ? "Sign in again to see your global place." : online.Message;
        }
        catch { if (current == request) Error = "Couldn't load your global ranking right now."; }
        finally { if (current == request) Loading = false; }
    }
}
