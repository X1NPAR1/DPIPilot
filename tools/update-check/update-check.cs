#:property PublishAot=false
#:project ../../src/DPIPilot.Core/DPIPilot.Core.csproj
using DPIPilot.Core;
using DPIPilot.Core.Updates;

// Gerçek GitHub API'sine karşı denetim: hangi sürüm seçiliyor, özet (digest) var mı. Hiçbir şey kurmaz.
using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
foreach (var (repo, pre) in new[] { (GoodbyeDpiUpdater.Repo, true), (AppInfo.AppRepo, false) })
{
    var r = await GitHubReleases.LatestAsync(http, repo, CancellationToken.None, pre);
    Console.WriteLine($"{repo}: {(r is null ? "yayın yok" : r.Tag)}");
    if (r is null) continue;
    foreach (var a in r.Assets) Console.WriteLine($"  {a.Name} {a.Size} B sha256={a.Sha256 ?? "(yok)"}");
}
Console.WriteLine($"Gömülü GoodbyeDPI {AppInfo.GoodbyeDpiVersion} → güncelleme gerekli mi: {VersionTag.IsNewer((await GitHubReleases.LatestAsync(http, GoodbyeDpiUpdater.Repo, CancellationToken.None, true))!.Tag, AppInfo.GoodbyeDpiVersion)}");
