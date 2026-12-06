// SPDX-License-Identifier: Apache-2.0
using Avalonia.Headless.XUnit;
using Xunit;
namespace PCL.Tests;

/// <summary>
/// 对本地 Blessing Skin（127.0.0.1:18080）跑一遍完整设备码链路，服务器没起时自动跳过。
/// </summary>
public class YggdrasilConnectIntegrationTests {
    private const string Root = "http://127.0.0.1:18080/api/yggdrasil";

    private static bool ServerUp() {
        try {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            return http.GetAsync("http://127.0.0.1:18080/api/yggdrasil").GetAwaiter().GetResult().IsSuccessStatusCode;
        } catch { return false; }
    }

    [AvaloniaFact]
    public void Device_code_flow_works_against_local_server() {
        if (!ServerUp()) return;
        var code = global::PCL.ModYggdrasilConnect.RequestDeviceCode(Root);
        Assert.False(string.IsNullOrWhiteSpace(code.DeviceCode));
        Assert.False(string.IsNullOrWhiteSpace(code.UserCode));
        Assert.Contains("yggc/verify", code.VerificationUriComplete);
        Assert.True(code.Interval > 0);

        // 模拟用户在网页上批准：直接写服务端缓存（真实流程由浏览器完成）
        Approve(code.DeviceCode);
        var bearer = global::PCL.ModYggdrasilConnect.PollDeviceToken(Root, code);
        Assert.False(string.IsNullOrWhiteSpace(bearer));

        var profiles = global::PCL.ModYggdrasilConnect.GetProfiles(Root, bearer);
        Assert.NotEmpty(profiles);

        var session = global::PCL.ModYggdrasilConnect.ExchangeMinecraftToken(Root, bearer, profiles[0].Item1);
        Assert.False(string.IsNullOrWhiteSpace(session.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(session.ClientToken));
        Assert.Equal(profiles[0].Item1, session.Uuid);
        Assert.False(string.IsNullOrWhiteSpace(session.Name));
    }

    private static void Approve(string deviceCode) {
        var ini = "/tmp/php-ini-bs";
        var psi = new System.Diagnostics.ProcessStartInfo("php") {
            WorkingDirectory = "/home/kyle/Development/PCL.Avalonia/reference/blessing-skin-server",
            RedirectStandardOutput = true, UseShellExecute = false
        };
        psi.ArgumentList.Add("artisan");
        psi.ArgumentList.Add("tinker");
        psi.ArgumentList.Add("--execute=$r=Cache::get('yggc-device-" + deviceCode + "');$r['status']='approved';$r['uid']=1;Cache::put('yggc-device-" + deviceCode + "',$r,now()->addSeconds(600));");
        psi.Environment["PHP_INI_SCAN_DIR"] = "/etc/php/conf.d:" + ini;
        using var p = System.Diagnostics.Process.Start(psi)!;
        p.WaitForExit(60_000);
    }
}
