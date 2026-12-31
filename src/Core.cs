using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace NetFix
{
    public enum CheckState
    {
        Unknown,
        Running,
        Ok,
        Warn,
        Fail
    }

    public enum RepairOutcomeKind
    {
        Fixed,
        RebootRequired,
        NotApplicable,
        Failed
    }

    public sealed class DiagCheck
    {
        public string Label { get; private set; }
        public CheckState State { get; set; }
        public string Value { get; set; }

        public DiagCheck(string label)
        {
            Label = label;
            State = CheckState.Unknown;
            Value = "—";
        }
    }

    public sealed class DiagReport
    {
        public DiagCheck Adapter { get; private set; }
        public DiagCheck Gateway { get; private set; }
        public DiagCheck Dns { get; private set; }
        public DiagCheck Internet { get; private set; }

        public CheckState VerdictState { get; set; }
        public string VerdictTitle { get; set; }
        public string VerdictDetail { get; set; }

        public bool AdapterUp { get; set; }
        public bool HasValidIp { get; set; }
        public bool DhcpKnown { get; set; }
        public bool DhcpEnabled { get; set; }
        public string AdapterName { get; set; }
        public string AdapterDescription { get; set; }
        public string AdapterType { get; set; }
        public string IPv4 { get; set; }
        public string GatewayAddress { get; set; }
        public string DnsServers { get; set; }

        public bool GatewayOk { get; set; }
        public bool DnsOk { get; set; }
        public bool InternetOk { get; set; }
        public bool UsedProxy { get; set; }
        public bool ProxyConfigured { get; set; }
        public bool ProxyBroken { get; set; }
        public string ProxySummary { get; set; }

        public DateTime FinishedAt { get; set; }

        public DiagReport()
        {
            Adapter = new DiagCheck("网卡");
            Gateway = new DiagCheck("网关");
            Dns = new DiagCheck("DNS");
            Internet = new DiagCheck("互联网");
            VerdictState = CheckState.Unknown;
            VerdictTitle = "等待诊断";
            VerdictDetail = "点击“开始诊断”检测网络连接状态。";
            AdapterName = "";
            AdapterDescription = "";
            AdapterType = "";
            IPv4 = "";
            GatewayAddress = "";
            DnsServers = "";
            ProxySummary = "";
            FinishedAt = DateTime.Now;
        }
    }

    public sealed class RepairOutcome
    {
        public RepairOutcomeKind Kind { get; set; }
        public string Message { get; set; }
        public DiagReport AfterReport { get; set; }

        public bool RebootRequired
        {
            get { return Kind == RepairOutcomeKind.RebootRequired; }
        }
    }

    internal sealed class CmdResult
    {
        public int ExitCode;
        public bool TimedOut;
        public readonly List<string> Lines = new List<string>();
    }

    public static class NetInfo
    {
        public static bool IsAdmin()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static string GetOsName()
        {
            string product = "";
            string display = "";
            string build = "";
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        product = key.GetValue("ProductName") as string;
                        display = key.GetValue("DisplayVersion") as string;
                        build = key.GetValue("CurrentBuild") as string;
                    }
                }
            }
            catch
            {
            }

            int buildNumber = 0;
            int.TryParse(build, out buildNumber);
            if (string.IsNullOrEmpty(product))
            {
                return Environment.OSVersion.VersionString;
            }
            if (buildNumber >= 22000 && product.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
            {
                product = "Windows 11" + product.Substring("Windows 10".Length);
            }

            string text = product;
            if (!string.IsNullOrEmpty(display))
            {
                text += " " + display;
            }
            if (!string.IsNullOrEmpty(build))
            {
                text += " (Build " + build + ")";
            }
            return text;
        }

        internal static CmdResult RunHidden(string exeName, string arguments, int timeoutMs)
        {
            CmdResult result = new CmdResult();
            result.ExitCode = -1;
            string path = Path.Combine(Environment.SystemDirectory, exeName);
            if (!File.Exists(path))
            {
                path = exeName;
            }

            ProcessStartInfo psi = new ProcessStartInfo(path, arguments);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try
            {
                Encoding encoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
                psi.StandardOutputEncoding = encoding;
                psi.StandardErrorEncoding = encoding;
            }
            catch
            {
            }

            List<string> output = new List<string>();
            object gate = new object();
            DataReceivedEventHandler handler = delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data != null)
                {
                    lock (gate)
                    {
                        output.Add(e.Data);
                    }
                }
            };

            try
            {
                using (Process process = new Process())
                {
                    process.StartInfo = psi;
                    process.OutputDataReceived += handler;
                    process.ErrorDataReceived += handler;
                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    bool exited = process.WaitForExit(timeoutMs);
                    if (!exited)
                    {
                        result.TimedOut = true;
                        try
                        {
                            process.Kill();
                        }
                        catch
                        {
                        }
                        try
                        {
                            process.WaitForExit(2000);
                        }
                        catch
                        {
                        }
                    }
                    else
                    {
                        process.WaitForExit();
                    }

                    try
                    {
                        result.ExitCode = process.HasExited ? process.ExitCode : -1;
                    }
                    catch
                    {
                        result.ExitCode = -1;
                    }
                }
            }
            catch (Exception ex)
            {
                result.ExitCode = -1;
                lock (gate)
                {
                    output.Add(ex.Message);
                }
            }

            lock (gate)
            {
                result.Lines.AddRange(output);
            }
            return result;
        }
    }

    public static class NetDiag
    {
        private sealed class AdapterInfo
        {
            public NetworkInterface Nic;
            public string Name;
            public string Description;
            public string TypeText;
            public string SpeedText;
            public bool HasValidIp;
            public string IPv4Text;
            public string IPv4Raw;
            public bool HasGateway;
            public string Gateway;
            public string DnsText;
            public bool DhcpKnown;
            public bool DhcpEnabled;
            public bool IsVirtual;
            public int Score;
        }

        public static DiagReport Run(Action<string> log, Action<string, CheckState, string> progress, bool includeHeader)
        {
            if (log == null)
            {
                log = delegate { };
            }
            if (progress == null)
            {
                progress = delegate { };
            }

            DiagReport report = new DiagReport();
            if (includeHeader)
            {
                log("网络故障诊断 v1.0.0  ·  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                log("系统: " + NetInfo.GetOsName() + "  |  管理员权限: " + (NetInfo.IsAdmin() ? "是" : "否"));
            }

            progress("adapter", CheckState.Running, "检测中");
            log("");
            log("【1/4】网络适配器");

            List<AdapterInfo> active = new List<AdapterInfo>();
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    try
                    {
                        if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        {
                            continue;
                        }
                        if (nic.OperationalStatus != OperationalStatus.Up)
                        {
                            continue;
                        }
                        active.Add(Inspect(nic));
                    }
                    catch
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                log("枚举网络适配器失败: " + ex.Message);
            }

            if (active.Count > 0 &&
                active.All(delegate(AdapterInfo a) { return a.IsVirtual; }) &&
                active.All(delegate(AdapterInfo a) { return !a.HasGateway; }))
            {
                log("仅检测到虚拟网卡（如 VMware / VPN），未发现可用的物理网络连接。");
                active.Clear();
            }

            if (active.Count == 0)
            {
                report.AdapterUp = false;
                report.Adapter.State = CheckState.Fail;
                report.Adapter.Value = "未连接";
                report.Gateway.State = CheckState.Unknown;
                report.Gateway.Value = "未测试";
                report.Dns.State = CheckState.Unknown;
                report.Dns.Value = "未测试";
                report.Internet.State = CheckState.Fail;
                report.Internet.Value = "未连接";
                report.VerdictState = CheckState.Fail;
                report.VerdictTitle = "未连接到网络";
                report.VerdictDetail = "未检测到已连接的网络适配器。请开启 Wi-Fi 或插入网线后重试。";

                log("未检测到可用的网络连接。");
                progress("adapter", CheckState.Fail, "未连接");
                progress("gateway", CheckState.Unknown, "未测试");
                progress("dns", CheckState.Unknown, "未测试");
                progress("internet", CheckState.Fail, "未连接");
                Finalize(report, log);
                return report;
            }

            AdapterInfo primary = PickPrimary(active);
            report.AdapterUp = true;
            report.HasValidIp = primary.HasValidIp;
            report.DhcpKnown = primary.DhcpKnown;
            report.DhcpEnabled = primary.DhcpEnabled;
            report.AdapterName = primary.Name;
            report.AdapterDescription = primary.Description;
            report.AdapterType = primary.TypeText;
            report.IPv4 = primary.HasValidIp ? primary.IPv4Text : primary.IPv4Raw;
            report.GatewayAddress = primary.HasGateway ? primary.Gateway : "";
            report.DnsServers = primary.DnsText;

            if (active.Count > 1)
            {
                log("发现 " + active.Count + " 个已启用适配器，优先检测：" + primary.Name);
            }
            log("活动适配器: " + primary.Name + "（" + primary.TypeText + "，" + primary.SpeedText + "）");
            if (!string.IsNullOrEmpty(primary.Description) && !string.Equals(primary.Description, primary.Name, StringComparison.OrdinalIgnoreCase))
            {
                log("设备: " + primary.Description);
            }

            if (primary.HasValidIp)
            {
                log("IPv4: " + primary.IPv4Text + "  |  DHCP: " + DhcpText(primary) + "  |  网关: " + (primary.HasGateway ? primary.Gateway : "未配置"));
                report.Adapter.State = CheckState.Ok;
                report.Adapter.Value = "已连接";
                log("适配器检查正常。");
                progress("adapter", CheckState.Ok, "已连接");
            }
            else
            {
                if (!string.IsNullOrEmpty(primary.IPv4Raw))
                {
                    log("IPv4: " + primary.IPv4Raw + "（169.254.x.x 自动专用地址，无效）  |  DHCP: " + DhcpText(primary));
                }
                else
                {
                    log("IPv4: 未获取  |  DHCP: " + DhcpText(primary));
                }
                report.Adapter.State = CheckState.Fail;
                report.Adapter.Value = "无有效 IP";
                log("适配器检查异常：未获取到有效的 IPv4 地址。");
                progress("adapter", CheckState.Fail, "无有效 IP");
            }
            log("DNS: " + primary.DnsText);

            ReadProxy(report, log);

            if (!primary.HasValidIp)
            {
                report.Gateway.State = CheckState.Unknown;
                report.Gateway.Value = "未测试";
                report.Dns.State = CheckState.Unknown;
                report.Dns.Value = "未测试";
                report.Internet.State = CheckState.Fail;
                report.Internet.Value = "不可用";
                report.VerdictState = CheckState.Fail;
                report.VerdictTitle = "未能获取有效 IP 地址";
                report.VerdictDetail = "网络适配器已连接，但没有获取到有效的 IPv4 地址。请点击“一键修复”重新获取地址。";
                progress("gateway", CheckState.Unknown, "未测试");
                progress("dns", CheckState.Unknown, "未测试");
                progress("internet", CheckState.Fail, "不可用");
                Finalize(report, log);
                return report;
            }

            // ---- Gateway ----
            progress("gateway", CheckState.Running, "检测中");
            log("");
            log("【2/4】网关连通性");
            if (primary.HasGateway)
            {
                IPAddress gatewayIp;
                bool parsed = IPAddress.TryParse(primary.Gateway, out gatewayIp);
                bool gatewayOk = parsed && PingTest(gatewayIp);
                report.GatewayOk = gatewayOk;
                if (gatewayOk)
                {
                    report.Gateway.State = CheckState.Ok;
                    report.Gateway.Value = "可达";
                    log("网关 " + primary.Gateway + " 可达。");
                    progress("gateway", CheckState.Ok, "可达");
                }
                else
                {
                    report.Gateway.State = CheckState.Warn;
                    report.Gateway.Value = "不可达";
                    log("网关 " + primary.Gateway + " 无响应（可能禁用了 Ping，或连接异常）。");
                    progress("gateway", CheckState.Warn, "不可达");
                }
            }
            else
            {
                report.GatewayOk = false;
                report.Gateway.State = CheckState.Fail;
                report.Gateway.Value = "未配置";
                log("未找到默认网关。");
                progress("gateway", CheckState.Fail, "未配置");
            }

            // ---- DNS ----
            progress("dns", CheckState.Running, "检测中");
            log("");
            log("【3/4】DNS 域名解析");
            bool dnsTimedOut = false;
            bool dnsOk = DnsTest(out dnsTimedOut);
            report.DnsOk = dnsOk;
            if (dnsOk)
            {
                report.Dns.State = CheckState.Ok;
                report.Dns.Value = "正常";
                log("域名解析正常（测试域名：www.baidu.com、www.qq.com）。");
                progress("dns", CheckState.Ok, "正常");
            }
            else
            {
                report.Dns.State = CheckState.Fail;
                report.Dns.Value = dnsTimedOut ? "超时" : "异常";
                log("域名解析" + (dnsTimedOut ? "超时" : "失败") + "（测试域名：www.baidu.com、www.qq.com）。");
                progress("dns", CheckState.Fail, report.Dns.Value);
            }

            // ---- Internet ----
            progress("internet", CheckState.Running, "检测中");
            log("");
            log("【4/4】互联网访问");
            bool useProxy = report.ProxyConfigured;
            string detail = "";
            bool internetOk = false;
            bool viaProxy = false;

            if (useProxy)
            {
                log("检测到系统代理配置，先按系统代理方式访问测试地址...");
                bool proxyOk = ProbeAll(true, out detail);
                if (proxyOk)
                {
                    internetOk = true;
                    viaProxy = true;
                    log("经系统代理访问互联网成功（" + detail + "）。");
                }
                else
                {
                    log("经系统代理访问失败（" + detail + "），改用直连方式复测...");
                    string directDetail;
                    bool directOk = ProbeAll(false, out directDetail);
                    if (directOk)
                    {
                        report.ProxyBroken = true;
                        report.UsedProxy = false;
                        log("直连方式可以访问互联网（" + directDetail + "），但系统代理不可用：判断为代理配置异常。");
                    }
                    else
                    {
                        detail = directDetail;
                        log("直连方式访问也失败（" + directDetail + "）。");
                    }
                }
            }
            else
            {
                internetOk = ProbeAll(false, out detail);
                if (internetOk)
                {
                    log("互联网访问正常（" + detail + "）。");
                }
                else
                {
                    log("互联网访问失败（" + detail + "）。");
                }
            }

            report.InternetOk = internetOk;
            report.UsedProxy = viaProxy;
            if (internetOk)
            {
                report.Internet.State = CheckState.Ok;
                report.Internet.Value = "畅通";
                progress("internet", CheckState.Ok, "畅通");
            }
            else if (report.ProxyBroken)
            {
                report.Internet.State = CheckState.Warn;
                report.Internet.Value = "代理异常";
                progress("internet", CheckState.Warn, "代理异常");
            }
            else
            {
                report.Internet.State = CheckState.Fail;
                report.Internet.Value = "不可达";
                progress("internet", CheckState.Fail, "不可达");
            }

            if (!report.InternetOk && report.Gateway.State == CheckState.Warn)
            {
                report.Gateway.State = CheckState.Fail;
                report.Gateway.Value = "不可达";
                progress("gateway", CheckState.Fail, "不可达");
                log("结合外网检测结果判断：网关不可达。");
            }

            BuildVerdict(report);
            Finalize(report, log);
            return report;
        }

        private static AdapterInfo Inspect(NetworkInterface nic)
        {
            AdapterInfo info = new AdapterInfo();
            info.Nic = nic;
            info.Name = nic.Name;
            info.Description = nic.Description;
            info.TypeText = TypeText(nic.NetworkInterfaceType);
            info.SpeedText = SpeedText(nic.Speed);
            info.DnsText = "未配置";
            info.IPv4Text = "";
            info.IPv4Raw = "";
            info.Gateway = "";
            info.IsVirtual = LooksVirtual(nic.Name + " " + nic.Description) ||
                            nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel;

            IPInterfaceProperties props = null;
            try
            {
                props = nic.GetIPProperties();
            }
            catch
            {
            }

            if (props != null)
            {
                try
                {
                    IPv4InterfaceProperties v4Props = props.GetIPv4Properties();
                    info.DhcpKnown = true;
                    info.DhcpEnabled = v4Props.IsDhcpEnabled;
                }
                catch
                {
                    info.DhcpKnown = false;
                }

                UnicastIPAddressInformation valid = null;
                UnicastIPAddressInformation any = null;
                try
                {
                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua.Address == null || ua.Address.AddressFamily != AddressFamily.InterNetwork)
                        {
                            continue;
                        }
                        if (any == null)
                        {
                            any = ua;
                        }
                        if (ua.Address.Equals(IPAddress.Any) || IPAddress.IsLoopback(ua.Address) || IsApipa(ua.Address))
                        {
                            continue;
                        }
                        valid = ua;
                        break;
                    }
                }
                catch
                {
                }

                if (valid != null)
                {
                    info.HasValidIp = true;
                    info.IPv4Raw = valid.Address.ToString();
                    try
                    {
                        if (valid.IPv4Mask != null && !valid.IPv4Mask.Equals(IPAddress.Any))
                        {
                            info.IPv4Text = valid.Address + " / " + valid.IPv4Mask;
                        }
                        else
                        {
                            info.IPv4Text = valid.Address.ToString();
                        }
                    }
                    catch
                    {
                        info.IPv4Text = valid.Address.ToString();
                    }
                }
                else if (any != null)
                {
                    info.IPv4Raw = any.Address.ToString();
                }

                try
                {
                    foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                    {
                        if (gw.Address != null && gw.Address.AddressFamily == AddressFamily.InterNetwork && !gw.Address.Equals(IPAddress.Any))
                        {
                            info.HasGateway = true;
                            info.Gateway = gw.Address.ToString();
                            break;
                        }
                    }
                }
                catch
                {
                }

                List<string> dns = new List<string>();
                try
                {
                    foreach (IPAddress address in props.DnsAddresses)
                    {
                        if (address != null && address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))
                        {
                            dns.Add(address.ToString());
                        }
                    }
                }
                catch
                {
                }
                if (dns.Count == 0)
                {
                    try
                    {
                        foreach (IPAddress address in props.DnsAddresses)
                        {
                            if (address != null && address.AddressFamily == AddressFamily.InterNetworkV6)
                            {
                                dns.Add(address.ToString());
                            }
                        }
                    }
                    catch
                    {
                    }
                }
                if (dns.Count > 0)
                {
                    info.DnsText = string.Join(", ", dns.ToArray());
                }
            }

            int score = 0;
            if (info.HasGateway)
            {
                score += 200;
            }
            if (info.HasValidIp)
            {
                score += 100;
            }
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                nic.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet ||
                nic.NetworkInterfaceType == NetworkInterfaceType.FastEthernetT ||
                nic.NetworkInterfaceType == NetworkInterfaceType.FastEthernetFx ||
                nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
            {
                score += 20;
            }
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
            {
                score -= 10;
            }
            if (info.IsVirtual)
            {
                score -= 5;
            }
            info.Score = score;
            return info;
        }

        private static AdapterInfo PickPrimary(List<AdapterInfo> active)
        {
            List<AdapterInfo> withGateway = active.Where(delegate(AdapterInfo a) { return a.HasGateway; }).ToList();
            List<AdapterInfo> pool = withGateway.Count > 0 ? withGateway : active;

            if (withGateway.Count == 0)
            {
                List<AdapterInfo> physical = pool.Where(delegate(AdapterInfo a) { return !a.IsVirtual; }).ToList();
                if (physical.Count > 0)
                {
                    pool = physical;
                }
            }

            return pool.OrderByDescending(delegate(AdapterInfo a) { return a.Score; }).First();
        }

        private static string TypeText(NetworkInterfaceType type)
        {
            switch (type)
            {
                case NetworkInterfaceType.Ethernet:
                case NetworkInterfaceType.FastEthernetT:
                case NetworkInterfaceType.FastEthernetFx:
                case NetworkInterfaceType.GigabitEthernet:
                    return "以太网";
                case NetworkInterfaceType.Wireless80211:
                    return "无线网络 (WLAN)";
                case NetworkInterfaceType.Ppp:
                    return "宽带连接";
                case NetworkInterfaceType.Tunnel:
                    return "隧道/VPN";
                default:
                    return type.ToString();
            }
        }

        private static string SpeedText(long bitsPerSecond)
        {
            if (bitsPerSecond <= 0)
            {
                return "速率未知";
            }
            if (bitsPerSecond >= 1000000000L)
            {
                return (bitsPerSecond / 1000000000.0).ToString("0.#", CultureInfo.InvariantCulture) + " Gbps";
            }
            if (bitsPerSecond >= 1000000L)
            {
                return (bitsPerSecond / 1000000.0).ToString("0.#", CultureInfo.InvariantCulture) + " Mbps";
            }
            if (bitsPerSecond >= 1000L)
            {
                return (bitsPerSecond / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + " Kbps";
            }
            return bitsPerSecond.ToString(CultureInfo.InvariantCulture) + " bps";
        }

        private static bool LooksVirtual(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            string[] keys = { "vmware", "virtual", "hyper-v", "vethernet", "virtualbox", "tap-windows", "wintun", "npcap", "loopback", "km-test", "vpn", "tailscale", "zerotier", "wireguard", "openvpn" };
            string lower = text.ToLowerInvariant();
            foreach (string key in keys)
            {
                if (lower.IndexOf(key, StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsApipa(IPAddress address)
        {
            if (address == null || address.AddressFamily != AddressFamily.InterNetwork)
            {
                return false;
            }
            byte[] bytes = address.GetAddressBytes();
            return bytes.Length == 4 && bytes[0] == 169 && bytes[1] == 254;
        }

        private static string DhcpText(AdapterInfo info)
        {
            if (!info.DhcpKnown)
            {
                return "未知";
            }
            return info.DhcpEnabled ? "是" : "否（静态）";
        }

        private static void ReadProxy(DiagReport report, Action<string> log)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                {
                    if (key == null)
                    {
                        return;
                    }

                    bool enabled = false;
                    try
                    {
                        object value = key.GetValue("ProxyEnable");
                        if (value != null)
                        {
                            enabled = Convert.ToInt32(value, CultureInfo.InvariantCulture) != 0;
                        }
                    }
                    catch
                    {
                    }

                    string server = key.GetValue("ProxyServer") as string;
                    string pac = key.GetValue("AutoConfigURL") as string;
                    bool hasServer = enabled && !string.IsNullOrWhiteSpace(server);
                    bool hasPac = !string.IsNullOrWhiteSpace(pac);

                    List<string> parts = new List<string>();
                    if (hasServer)
                    {
                        parts.Add("代理服务器 " + server);
                    }
                    if (hasPac)
                    {
                        parts.Add("自动配置脚本 " + pac);
                    }

                    report.ProxyConfigured = hasServer || hasPac;
                    report.ProxySummary = string.Join("；", parts.ToArray());
                    if (report.ProxyConfigured)
                    {
                        log("系统代理: 已配置（" + report.ProxySummary + "）");
                    }
                    else
                    {
                        log("系统代理: 未启用");
                    }
                }
            }
            catch (Exception ex)
            {
                log("读取系统代理设置失败: " + ex.Message);
            }
        }

        private static bool PingTest(IPAddress address)
        {
            try
            {
                using (Ping ping = new Ping())
                {
                    byte[] buffer = new byte[32];
                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        PingReply reply = ping.Send(address, 1000, buffer);
                        if (reply != null && reply.Status == IPStatus.Success)
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static Task<bool> ResolveAsync(string host)
        {
            return Task.Run(delegate
            {
                try
                {
                    IPAddress[] addresses = Dns.GetHostAddresses(host);
                    return addresses != null && addresses.Length > 0;
                }
                catch
                {
                    return false;
                }
            });
        }

        private static bool DnsTest(out bool timedOut)
        {
            timedOut = false;
            Task<bool> first = ResolveAsync("www.baidu.com");
            Task<bool> second = ResolveAsync("www.qq.com");
            try
            {
                int index = Task.WaitAny(new Task[] { first, second }, 3500);
                if (index < 0)
                {
                    timedOut = true;
                    return false;
                }

                Task<bool> winner = index == 0 ? first : second;
                if (winner.Result)
                {
                    return true;
                }

                Task<bool> other = index == 0 ? second : first;
                if (!other.Wait(800))
                {
                    timedOut = true;
                    return false;
                }
                return other.Result;
            }
            catch
            {
                return false;
            }
        }

        private static string WebStatusText(WebExceptionStatus status)
        {
            switch (status)
            {
                case WebExceptionStatus.Timeout:
                    return "超时";
                case WebExceptionStatus.NameResolutionFailure:
                    return "域名解析失败";
                case WebExceptionStatus.ProxyNameResolutionFailure:
                    return "代理域名解析失败";
                case WebExceptionStatus.ConnectFailure:
                    return "无法连接";
                case WebExceptionStatus.TrustFailure:
                    return "证书错误";
                case WebExceptionStatus.SecureChannelFailure:
                    return "安全通道失败";
                case WebExceptionStatus.ConnectionClosed:
                    return "连接被关闭";
                case WebExceptionStatus.KeepAliveFailure:
                    return "长连接失败";
                case WebExceptionStatus.ReceiveFailure:
                    return "接收失败";
                case WebExceptionStatus.SendFailure:
                    return "发送失败";
                case WebExceptionStatus.RequestCanceled:
                    return "请求超时";
                default:
                    return "连接失败";
            }
        }

        private static string ReadBody(HttpWebResponse response)
        {
            try
            {
                using (Stream stream = response.GetResponseStream())
                {
                    if (stream == null)
                    {
                        return "";
                    }
                    byte[] buffer = new byte[2048];
                    int total = 0;
                    while (total < buffer.Length)
                    {
                        int read = stream.Read(buffer, total, buffer.Length - total);
                        if (read <= 0)
                        {
                            break;
                        }
                        total += read;
                    }
                    return Encoding.ASCII.GetString(buffer, 0, total);
                }
            }
            catch
            {
                return "";
            }
        }

        private static string ShortMessage(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return "连接失败";
            }
            string single = message.Replace("\r", " ").Replace("\n", " ").Trim();
            if (single.Length > 48)
            {
                return single.Substring(0, 48) + "...";
            }
            return single;
        }

        private static bool TryEndpoint(string url, bool useSystemProxy, out string reason)
        {
            reason = "";
            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = "GET";
                request.Timeout = 3000;
                request.ReadWriteTimeout = 3000;
                request.AllowAutoRedirect = true;
                request.KeepAlive = false;
                request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) NetFix/1.0";
                if (!useSystemProxy)
                {
                    request.Proxy = null;
                }

                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                {
                    int code = (int)response.StatusCode;
                    if (url.IndexOf("msftconnecttest", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (code != 200)
                        {
                            reason = "HTTP " + code;
                            return false;
                        }
                        string body = ReadBody(response);
                        if (body.IndexOf("Microsoft Connect Test", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return true;
                        }
                        reason = "响应内容异常";
                        return false;
                    }

                    if (code == 204)
                    {
                        return true;
                    }
                    reason = "HTTP " + code;
                    return false;
                }
            }
            catch (WebException ex)
            {
                if (ex.Status == WebExceptionStatus.ProtocolError && ex.Response is HttpWebResponse)
                {
                    try
                    {
                        using (HttpWebResponse response = (HttpWebResponse)ex.Response)
                        {
                            reason = "HTTP " + (int)response.StatusCode;
                        }
                    }
                    catch
                    {
                        reason = "HTTP 错误";
                    }
                }
                else
                {
                    reason = WebStatusText(ex.Status);
                }
                return false;
            }
            catch (Exception ex)
            {
                reason = ShortMessage(ex.Message);
                return false;
            }
        }

        private static bool ProbeAll(bool useSystemProxy, out string detail)
        {
            string[] urls =
            {
                "http://www.msftconnecttest.com/connecttest.txt",
                "http://connect.rom.miui.com/generate_204"
            };
            List<string> reasons = new List<string>();
            foreach (string url in urls)
            {
                string reason;
                if (TryEndpoint(url, useSystemProxy, out reason))
                {
                    try
                    {
                        detail = new Uri(url).Host;
                    }
                    catch
                    {
                        detail = url;
                    }
                    return true;
                }

                string label = url;
                try
                {
                    Uri uri = new Uri(url);
                    label = uri.Host + uri.AbsolutePath;
                }
                catch
                {
                }
                reasons.Add(label + ": " + reason);
            }
            detail = string.Join("；", reasons.ToArray());
            return false;
        }

        private static void BuildVerdict(DiagReport report)
        {
            if (report.InternetOk)
            {
                if (report.Dns.State != CheckState.Ok)
                {
                    report.VerdictState = CheckState.Warn;
                    report.VerdictTitle = "网络可用，但 DNS 异常";
                    report.VerdictDetail = "互联网访问正常，但域名解析测试失败。建议点击“一键修复”刷新 DNS 缓存。";
                }
                else if (report.Gateway.State == CheckState.Warn)
                {
                    report.VerdictState = CheckState.Ok;
                    report.VerdictTitle = "网络连接正常";
                    report.VerdictDetail = "互联网访问正常；路由器未响应 Ping（可能已禁用 Ping），不影响上网。";
                }
                else
                {
                    report.VerdictState = CheckState.Ok;
                    report.VerdictTitle = "网络连接正常";
                    report.VerdictDetail = report.UsedProxy
                        ? "各环节检测通过，当前通过系统代理正常上网。"
                        : "各环节检测通过，可以正常上网。";
                }
                return;
            }

            if (report.ProxyBroken)
            {
                report.VerdictState = CheckState.Warn;
                report.VerdictTitle = "系统代理异常";
                report.VerdictDetail = "直连网络正常，但系统代理无法访问互联网。请关闭代理或修复代理软件后重试。";
                return;
            }

            if (report.Dns.State != CheckState.Ok)
            {
                report.VerdictState = CheckState.Fail;
                report.VerdictTitle = "DNS 解析异常";
                report.VerdictDetail = report.Gateway.State == CheckState.Fail
                    ? "域名解析失败，且默认网关未配置或不可达。请检查网线、Wi-Fi 与路由器后点击“一键修复”。"
                    : "域名解析失败，无法打开网页。请点击“一键修复”，自动刷新 DNS 并重新获取网络配置。";
                return;
            }

            if (report.Gateway.State == CheckState.Fail)
            {
                report.VerdictState = CheckState.Fail;
                if (string.IsNullOrEmpty(report.GatewayAddress))
                {
                    report.VerdictTitle = "未配置默认网关";
                    report.VerdictDetail = "请点击“一键修复”重新获取网络配置；若使用静态 IP，请检查默认网关设置。";
                }
                else
                {
                    report.VerdictTitle = "无法连接到网关";
                    report.VerdictDetail = "请检查网线、Wi-Fi 信号和路由器，或确认宽带是否正常，然后点击“一键修复”重试。";
                }
                return;
            }

            report.VerdictState = CheckState.Fail;
            report.VerdictTitle = "无法访问互联网";
            report.VerdictDetail = report.ProxyConfigured
                ? "局域网连接正常，但外网不可达；系统代理已启用，请一并检查代理设置后点击“一键修复”。"
                : "局域网连接正常，但外网不可达。请点击“一键修复”；若为公共 Wi-Fi，请先完成网页认证。";
        }

        private static void Finalize(DiagReport report, Action<string> log)
        {
            report.FinishedAt = DateTime.Now;
            log("");
            log(string.Format(
                "检测结果：网卡 {0} | 网关 {1} | DNS {2} | 互联网 {3}",
                report.Adapter.Value, report.Gateway.Value, report.Dns.Value, report.Internet.Value));
            log("结论：" + report.VerdictTitle + "。" + report.VerdictDetail);
        }
    }

    public static class RepairFlow
    {
        public static RepairOutcome Run(DiagReport before, Action<string> log, Action<string, CheckState, string> progress)
        {
            if (log == null)
            {
                log = delegate { };
            }
            if (progress == null)
            {
                progress = delegate { };
            }

            log("");
            log("开始一键修复");
            progress("phase", CheckState.Running, "repair");

            if (!before.AdapterUp)
            {
                log("未检测到已连接的网络适配器，无法自动修复。");
                return Make(RepairOutcomeKind.NotApplicable, "未检测到已连接的网络适配器。请先开启 Wi-Fi 或插入网线，然后重新诊断。", before);
            }

            if (before.ProxyBroken)
            {
                log("系统代理异常，重置网络组件无法解决该问题。");
                return Make(RepairOutcomeKind.NotApplicable, "直连网络正常，但系统代理无法访问互联网。请关闭代理或修复代理软件。", before);
            }

            RunStep("刷新 DNS 缓存", "ipconfig.exe", "/flushdns", 15000, log);

            if (before.DhcpEnabled)
            {
                string name = before.AdapterName == null ? "" : before.AdapterName.Replace("\"", "");
                string args = "/renew \"" + name + "\"";
                RunStep("重新获取 IP 地址 (" + name + ")", "ipconfig.exe", args, 30000, log);
            }
            else
            {
                log("当前为静态 IP 配置，跳过 DHCP 续租。");
            }

            log("");
            log("修复后复测");
            DiagReport after = NetDiag.Run(log, progress, false);

            if (after.HasValidIp && after.DnsOk && after.InternetOk && after.Adapter.State == CheckState.Ok)
            {
                log("修复完成：网络已恢复，无需重启。");
                return Make(RepairOutcomeKind.Fixed, "网络已恢复，可以正常上网。", after);
            }

            if (after.ProxyBroken)
            {
                log("系统代理仍然异常，重置网络组件无法解决。");
                return Make(RepairOutcomeKind.NotApplicable, "直连网络正常，但系统代理仍无法访问互联网。请关闭代理或修复代理软件。", after);
            }

            if (!after.AdapterUp)
            {
                log("修复后未检测到已连接的网络适配器。");
                return Make(RepairOutcomeKind.NotApplicable, "网络适配器已断开，请重新连接 Wi-Fi 或插入网线。", after);
            }

            log("");
            log("网络仍未恢复，正在重置 Winsock 与 TCP/IP 协议栈...");
            progress("phase", CheckState.Running, "reset");
            bool winsockOk = RunStep("重置 Winsock", "netsh.exe", "winsock reset", 20000, log);
            bool ipOk = RunStep("重置 TCP/IP", "netsh.exe", "int ip reset", 20000, log);

            if (winsockOk || ipOk)
            {
                log("修复完成：网络协议栈已重置，请重启电脑后生效。");
                return Make(RepairOutcomeKind.RebootRequired, "已重置 Winsock 与 TCP/IP，请重启电脑后生效。", after);
            }

            log("自动修复未能恢复网络，协议栈重置也未成功。");
            return Make(RepairOutcomeKind.Failed, "自动修复未能恢复网络。请检查路由器、宽带连接或联系网络管理员。", after);
        }

        private static RepairOutcome Make(RepairOutcomeKind kind, string message, DiagReport after)
        {
            RepairOutcome outcome = new RepairOutcome();
            outcome.Kind = kind;
            outcome.Message = message;
            outcome.AfterReport = after;
            return outcome;
        }

        private static bool RunStep(string title, string exeName, string arguments, int timeoutMs, Action<string> log)
        {
            log("> " + title + "  (" + exeName + " " + arguments + ")");
            CmdResult result = NetInfo.RunHidden(exeName, arguments, timeoutMs);
            foreach (string line in result.Lines)
            {
                string trimmed = line == null ? "" : line.TrimEnd();
                if (trimmed.Length > 0)
                {
                    log("    " + trimmed);
                }
            }
            if (result.TimedOut)
            {
                log("    命令执行超时。");
            }
            if (result.ExitCode != 0)
            {
                log("    命令退出码: " + result.ExitCode.ToString(CultureInfo.InvariantCulture));
            }

            bool ok = !result.TimedOut && result.ExitCode == 0;
            log(ok ? "    完成。" : "    失败。");
            return ok;
        }
    }
}
