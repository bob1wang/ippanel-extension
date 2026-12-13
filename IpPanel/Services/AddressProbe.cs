using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace IpPanel.Services;

/// <summary>一次探测得到的地址快照。任一字段可能为 null（取不到时）。</summary>
public sealed record IpSnapshot(
    string? Local,
    string? Public,
    string? AdapterName,
    string? Gateway,
    string? Error);

/// <summary>
/// 取址服务。内网用 UDP 出口探测（不实际发包、不经过 HTTP 代理），
/// 拿到首选出口 IPv4 后再匹配对应网卡名与默认网关；公网经系统代理访问 ipify。
/// </summary>
internal sealed class AddressProbe
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        UseProxy = true,
        AutomaticDecompression = DecompressionMethods.All,
    })
    {
        Timeout = TimeSpan.FromSeconds(8),
    };

    static AddressProbe()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("IpPanel/0.1");
    }

    public async Task<IpSnapshot> ProbeAsync(CancellationToken cancellationToken)
    {
        var (local, adapter, gateway) = GetLocalEndpoint();

        string? pub = null;
        string? error = null;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.ipify.org");
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(continueOnCapturedContext: false);
            response.EnsureSuccessStatusCode();
            var body = (await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false)).Trim();
            if (IPAddress.TryParse(body, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork)
            {
                pub = ip.ToString();
            }
            else
            {
                error = "公网返回非 IPv4";
            }
        }
        catch (Exception ex)
        {
            error = ex.GetType().Name;
        }

        return new IpSnapshot(local, pub, adapter, gateway, error);
    }

    private static (string? Ip, string? Adapter, string? Gateway) GetLocalEndpoint()
    {
        // UDP 不建连、不发数据，仅用于让系统路由栈填出首选出口地址；不走 HTTP 代理。
        string? local = null;
        try
        {
            using var udp = new UdpClient(AddressFamily.InterNetwork);
            udp.Connect("8.8.8.8", 53);
            if (udp.Client.LocalEndPoint is IPEndPoint endpoint)
            {
                local = endpoint.Address.ToString();
            }
        }
        catch
        {
            // 忽略，下面回退到枚举活动网卡。
        }

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }

            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            var properties = nic.GetIPProperties();
            foreach (var addr in properties.UnicastAddresses)
            {
                if (addr.Address.AddressFamily != AddressFamily.InterNetwork)
                {
                    continue;
                }

                if (string.Equals(addr.Address.ToString(), local, System.StringComparison.Ordinal))
                {
                    var gateway = properties.GatewayAddresses
                        .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
                    return (local, nic.Name, gateway?.Address.ToString());
                }
            }
        }

        // UDP 探测没匹配上时，回退到第一块活动网卡的首选 IPv4。
        var first = NetworkInterface.GetAllNetworkInterfaces()
            .FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up
                                 && n.NetworkInterfaceType != NetworkInterfaceType.Loopback);
        if (first is null)
        {
            return (local, null, null);
        }

        var props = first.GetIPProperties();
        var firstAddr = props.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork);
        var firstGateway = props.GatewayAddresses.FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
        return (firstAddr?.Address.ToString(), first.Name, firstGateway?.Address.ToString());
    }
}
