using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NetFix
{
    internal enum WorkMode
    {
        Diagnose,
        DiagnoseThenRepair,
        Repair
    }

    internal sealed class WorkResult
    {
        public DiagReport Report;
        public RepairOutcome Outcome;
        public bool IsRepair;
        public string Error;

        public static WorkResult Diagnostic(DiagReport report)
        {
            WorkResult result = new WorkResult();
            result.Report = report;
            result.IsRepair = false;
            return result;
        }

        public static WorkResult RepairDone(DiagReport before, RepairOutcome outcome)
        {
            WorkResult result = new WorkResult();
            result.Report = outcome != null && outcome.AfterReport != null ? outcome.AfterReport : before;
            result.Outcome = outcome;
            result.IsRepair = true;
            return result;
        }

        public static WorkResult Failed(string message)
        {
            WorkResult result = new WorkResult();
            result.Error = message;
            return result;
        }
    }

    public sealed class MainForm : Form
    {
        private const int BaseWidth = 760;
        private const int BaseHeight = 636;

        private readonly bool _autoRepair;
        private readonly StringBuilder _logBuffer = new StringBuilder();

        private Panel _header;
        private BrandMark _mark;
        private Label _versionLabel;
        private CardPanel _statusCard;
        private StatusGlyph _glyph;
        private Label _statusTitle;
        private Label _statusDetail;
        private PillLabel _badge;
        private Label _timeLabel;
        private CheckStrip _checks;
        private CardPanel _logCard;
        private Label _logTitle;
        private Label _logHint;
        private TextBox _logBox;
        private ActivityBar _activity;
        private FlatButton _btnDiagnose;
        private FlatButton _btnRepair;
        private FlatButton _btnCopy;
        private FlatButton _btnSettings;
        private ToolTip _tips;

        private bool _busy;
        private bool _started;
        private bool _closing;
        private DiagReport _lastReport;
        private DateTime _lastReportTime = DateTime.MinValue;

        public MainForm(bool autoRepair)
        {
            _autoRepair = autoRepair;
            BuildUi();
        }

        private void BuildUi()
        {
            SuspendLayout();
            Text = "网络故障诊断修复";
            Font = Theme.Font(9f, FontStyle.Regular);
            BackColor = Theme.Bg;
            ClientSize = new Size(BaseWidth, BaseHeight);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            DoubleBuffered = true;
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }

            // Header
            _header = new Panel();
            _header.Dock = DockStyle.Top;
            _header.Height = 76;
            _header.BackColor = Theme.Surface;
            _header.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.Border, 1f))
                {
                    e.Graphics.DrawLine(pen, 0, _header.Height - 1, _header.Width, _header.Height - 1);
                }
            };
            Controls.Add(_header);

            _mark = new BrandMark();
            _mark.Location = new Point(22, 17);
            _mark.Size = new Size(42, 42);
            _header.Controls.Add(_mark);

            Label title = new Label();
            title.AutoSize = true;
            title.Location = new Point(74, 13);
            title.Font = Theme.Font(16f, FontStyle.Bold);
            title.ForeColor = Theme.Text;
            title.BackColor = Theme.Surface;
            title.Text = "网络故障诊断修复";
            title.UseMnemonic = false;
            _header.Controls.Add(title);

            Label subtitle = new Label();
            subtitle.AutoSize = true;
            subtitle.Location = new Point(76, 43);
            subtitle.Font = Theme.Font(9f, FontStyle.Regular);
            subtitle.ForeColor = Theme.Muted;
            subtitle.BackColor = Theme.Surface;
            subtitle.Text = "快速定位断网原因 · 一键修复常见网络问题";
            subtitle.UseMnemonic = false;
            _header.Controls.Add(subtitle);

            _versionLabel = new Label();
            _versionLabel.AutoSize = true;
            _versionLabel.Font = Theme.Font(8.25f, FontStyle.Regular);
            _versionLabel.ForeColor = Theme.Faint;
            _versionLabel.BackColor = Theme.Surface;
            _versionLabel.Text = "v1.0.0";
            _versionLabel.UseMnemonic = false;
            _versionLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _versionLabel.Location = new Point(_header.ClientSize.Width - 22 - _versionLabel.Width, 22);
            _header.Controls.Add(_versionLabel);

            // Status card
            _statusCard = new CardPanel();
            _statusCard.Location = new Point(18, 90);
            _statusCard.Size = new Size(724, 112);
            Controls.Add(_statusCard);

            _glyph = new StatusGlyph();
            _glyph.Location = new Point(24, 30);
            _glyph.Size = new Size(52, 52);
            _statusCard.Controls.Add(_glyph);

            _statusTitle = new Label();
            _statusTitle.AutoSize = false;
            _statusTitle.Location = new Point(94, 20);
            _statusTitle.Size = new Size(456, 30);
            _statusTitle.Font = Theme.Font(15f, FontStyle.Bold);
            _statusTitle.ForeColor = Theme.Text;
            _statusTitle.BackColor = Theme.Surface;
            _statusTitle.Text = "等待诊断";
            _statusTitle.TextAlign = ContentAlignment.MiddleLeft;
            _statusTitle.AutoEllipsis = true;
            _statusTitle.UseMnemonic = false;
            _statusCard.Controls.Add(_statusTitle);

            _statusDetail = new Label();
            _statusDetail.AutoSize = false;
            _statusDetail.Location = new Point(94, 55);
            _statusDetail.Size = new Size(432, 42);
            _statusDetail.Font = Theme.Font(9f, FontStyle.Regular);
            _statusDetail.ForeColor = Theme.Muted;
            _statusDetail.BackColor = Theme.Surface;
            _statusDetail.Text = "点击“开始诊断”检测网络连接状态。";
            _statusDetail.UseMnemonic = false;
            _statusCard.Controls.Add(_statusDetail);

            _badge = new PillLabel();
            _badge.Location = new Point(588, 22);
            _badge.Size = new Size(112, 28);
            _badge.SetValue("等待诊断", CheckState.Unknown);
            _statusCard.Controls.Add(_badge);

            _timeLabel = new Label();
            _timeLabel.AutoSize = false;
            _timeLabel.Location = new Point(540, 57);
            _timeLabel.Size = new Size(160, 20);
            _timeLabel.Font = Theme.Font(8.25f, FontStyle.Regular);
            _timeLabel.ForeColor = Theme.Faint;
            _timeLabel.BackColor = Theme.Surface;
            _timeLabel.Text = "尚未检测";
            _timeLabel.TextAlign = ContentAlignment.MiddleRight;
            _timeLabel.UseMnemonic = false;
            _statusCard.Controls.Add(_timeLabel);

            // Check strip
            _checks = new CheckStrip();
            _checks.Location = new Point(18, 214);
            _checks.Size = new Size(724, 74);
            Controls.Add(_checks);

            // Log card
            _logCard = new CardPanel();
            _logCard.Location = new Point(18, 300);
            _logCard.Size = new Size(724, 252);
            Controls.Add(_logCard);

            _logTitle = new Label();
            _logTitle.AutoSize = true;
            _logTitle.Location = new Point(18, 12);
            _logTitle.Font = Theme.Font(10.5f, FontStyle.Bold);
            _logTitle.ForeColor = Theme.Text;
            _logTitle.BackColor = Theme.Surface;
            _logTitle.Text = "诊断详情";
            _logTitle.UseMnemonic = false;
            _logCard.Controls.Add(_logTitle);

            _logHint = new Label();
            _logHint.AutoSize = false;
            _logHint.Location = new Point(566, 13);
            _logHint.Size = new Size(140, 22);
            _logHint.Font = Theme.Font(8.25f, FontStyle.Regular);
            _logHint.ForeColor = Theme.Faint;
            _logHint.BackColor = Theme.Surface;
            _logHint.Text = "只读 · 可复制";
            _logHint.TextAlign = ContentAlignment.MiddleRight;
            _logHint.UseMnemonic = false;
            _logHint.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _logCard.Controls.Add(_logHint);

            _logBox = new TextBox();
            _logBox.Location = new Point(18, 42);
            _logBox.Size = new Size(688, 194);
            _logBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _logBox.Multiline = true;
            _logBox.ReadOnly = true;
            _logBox.BorderStyle = BorderStyle.None;
            _logBox.BackColor = Theme.Surface;
            _logBox.ForeColor = Color.FromArgb(51, 65, 85);
            _logBox.Font = Theme.Font(9f, FontStyle.Regular);
            _logBox.ScrollBars = ScrollBars.Vertical;
            _logBox.WordWrap = true;
            _logBox.HideSelection = false;
            _logBox.TabIndex = 4;
            _logCard.Controls.Add(_logBox);

            // Footer
            _activity = new ActivityBar();
            _activity.Location = new Point(18, 560);
            _activity.Size = new Size(724, 4);
            Controls.Add(_activity);

            _btnDiagnose = new FlatButton();
            _btnDiagnose.Text = "开始诊断";
            _btnDiagnose.Location = new Point(18, 574);
            _btnDiagnose.Size = new Size(118, 40);
            _btnDiagnose.TabIndex = 0;
            _btnDiagnose.AccessibleName = "开始网络诊断";
            _btnDiagnose.SetColors(Theme.Primary, Theme.PrimaryHover, Theme.PrimaryDown, Theme.Primary, Color.White);
            _btnDiagnose.Click += delegate { BeginDiagnose(); };
            Controls.Add(_btnDiagnose);

            _btnRepair = new FlatButton();
            _btnRepair.Text = "一键修复";
            _btnRepair.Location = new Point(146, 574);
            _btnRepair.Size = new Size(118, 40);
            _btnRepair.TabIndex = 1;
            _btnRepair.AccessibleName = "一键修复网络";
            _btnRepair.SetColors(Theme.Teal, Theme.TealHover, Theme.TealDown, Theme.Teal, Color.White);
            _btnRepair.Click += delegate { BeginRepair(); };
            Controls.Add(_btnRepair);

            _btnCopy = new FlatButton();
            _btnCopy.Text = "复制报告";
            _btnCopy.Location = new Point(486, 574);
            _btnCopy.Size = new Size(104, 40);
            _btnCopy.TabIndex = 2;
            _btnCopy.AccessibleName = "复制诊断报告";
            _btnCopy.SetColors(Color.White, Theme.GhostHover, Theme.GhostDown, Theme.GhostBorder, Theme.GhostText);
            _btnCopy.Click += delegate { CopyReport(); };
            Controls.Add(_btnCopy);

            _btnSettings = new FlatButton();
            _btnSettings.Text = "打开网络设置";
            _btnSettings.Location = new Point(600, 574);
            _btnSettings.Size = new Size(142, 40);
            _btnSettings.TabIndex = 3;
            _btnSettings.AccessibleName = "打开 Windows 网络设置";
            _btnSettings.SetColors(Color.White, Theme.GhostHover, Theme.GhostDown, Theme.GhostBorder, Theme.GhostText);
            _btnSettings.Click += delegate { OpenNetworkSettings(); };
            Controls.Add(_btnSettings);

            _tips = new ToolTip();
            _tips.AutoPopDelay = 7000;
            _tips.InitialDelay = 350;
            _tips.ReshowDelay = 100;
            _tips.ShowAlways = true;
            _tips.SetToolTip(_btnDiagnose, "重新检测网卡、网关、DNS 与互联网连接 (F5)");
            _tips.SetToolTip(_btnRepair, "刷新 DNS、续租 IP，必要时重置 Winsock/TCP/IP（会自动请求管理员权限）");
            _tips.SetToolTip(_btnCopy, "将诊断详情复制到剪贴板");
            _tips.SetToolTip(_btnSettings, "打开 Windows 的网络设置页面");

            ResumeLayout(true);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            FitToWorkingArea();
        }

        private void FitToWorkingArea()
        {
            try
            {
                Rectangle area = Screen.FromControl(this).WorkingArea;
                int overflow = Height - area.Height + 8;
                if (overflow <= 0)
                {
                    return;
                }

                float appliedScale = _logCard.Width / 724f;
                if (appliedScale < 1f)
                {
                    appliedScale = 1f;
                }
                int minLogHeight = (int)Math.Round(96f * appliedScale);
                int cut = Math.Min(overflow, Math.Max(0, _logCard.Height - minLogHeight));
                if (cut <= 0)
                {
                    return;
                }

                _logCard.Height -= cut;
                _activity.Top -= cut;
                _btnDiagnose.Top -= cut;
                _btnRepair.Top -= cut;
                _btnCopy.Top -= cut;
                _btnSettings.Top -= cut;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height - cut);
            }
            catch
            {
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!_started)
            {
                _started = true;
                StartWork(_autoRepair ? WorkMode.DiagnoseThenRepair : WorkMode.Diagnose);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _closing = true;
            base.OnFormClosing(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.F5 && !_busy)
            {
                BeginDiagnose();
                e.Handled = true;
            }
        }

        private void BeginDiagnose()
        {
            if (_busy)
            {
                return;
            }
            StartWork(WorkMode.Diagnose);
        }

        private void BeginRepair()
        {
            if (_busy)
            {
                return;
            }

            if (!NetInfo.IsAdmin())
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath, "--repair");
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    Process.Start(psi);
                    _closing = true;
                    Application.Exit();
                }
                catch (Win32Exception)
                {
                    AppendLogLine("未获得管理员权限，修复已取消。");
                    MessageBox.Show(
                        this,
                        "“一键修复”需要管理员权限。\n\n请在弹出的授权窗口中点击“是”，或右键本程序并选择“以管理员身份运行”。",
                        "需要管理员权限",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    AppendLogLine("无法启动管理员模式: " + ex.Message);
                    MessageBox.Show(
                        this,
                        "无法启动管理员模式：" + ex.Message,
                        "网络故障诊断修复",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
                return;
            }

            StartWork(WorkMode.Repair);
        }

        private void StartWork(WorkMode mode)
        {
            if (_busy)
            {
                return;
            }

            _busy = true;
            ClearLog();
            EnterBusyUi(mode);

            DiagReport cached = _lastReport;
            DateTime cachedAt = _lastReportTime;

            Task<WorkResult> worker = Task.Run<WorkResult>(delegate
            {
                try
                {
                    return RunWork(mode, cached, cachedAt);
                }
                catch (Exception ex)
                {
                    return WorkResult.Failed(ex.Message);
                }
            });

            worker.ContinueWith(delegate(Task<WorkResult> finished)
            {
                _busy = false;
                LeaveBusyUi();

                if (finished.IsFaulted || finished.IsCanceled)
                {
                    string message = finished.Exception != null
                        ? finished.Exception.GetBaseException().Message
                        : "后台任务被取消。";
                    ApplyError(message);
                    return;
                }

                WorkResult result = finished.Result;
                if (result.Error != null)
                {
                    ApplyError(result.Error);
                    return;
                }

                _lastReport = result.Report;
                _lastReportTime = DateTime.Now;
                if (result.IsRepair)
                {
                    ApplyRepairOutcome(result.Outcome, result.Report);
                }
                else
                {
                    ApplyReport(result.Report);
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private WorkResult RunWork(WorkMode mode, DiagReport cached, DateTime cachedAt)
        {
            if (mode == WorkMode.Diagnose || mode == WorkMode.DiagnoseThenRepair)
            {
                DiagReport report = NetDiag.Run(LogFromWorker, UpdateCheckFromWorker, true);
                if (mode == WorkMode.Diagnose)
                {
                    return WorkResult.Diagnostic(report);
                }

                RepairOutcome outcome = RepairFlow.Run(report, LogFromWorker, UpdateCheckFromWorker);
                return WorkResult.RepairDone(report, outcome);
            }

            DiagReport before = cached;
            double age = (DateTime.Now - cachedAt).TotalSeconds;
            if (before == null || age > 120 || age < -5)
            {
                LogFromWorker("诊断结果已过期，重新诊断...");
                before = NetDiag.Run(LogFromWorker, UpdateCheckFromWorker, true);
            }

            RepairOutcome repairOutcome = RepairFlow.Run(before, LogFromWorker, UpdateCheckFromWorker);
            return WorkResult.RepairDone(before, repairOutcome);
        }

        private void EnterBusyUi(WorkMode mode)
        {
            _btnDiagnose.Enabled = false;
            _btnRepair.Enabled = false;
            _btnCopy.Enabled = false;
            _btnSettings.Enabled = false;
            _activity.Active = true;

            if (mode == WorkMode.Repair)
            {
                _checks.SetAll(CheckState.Running, "修复中");
                SetStatus(CheckState.Running, "正在准备修复网络…", "正在准备刷新 DNS、续租 IP 并复测，请稍候。", "进行中", "处理中");
            }
            else if (mode == WorkMode.DiagnoseThenRepair)
            {
                _checks.SetAll(CheckState.Running, "检测中");
                SetStatus(CheckState.Running, "正在诊断并准备修复…", "诊断完成后将自动刷新 DNS、续租 IP 并复测。", "进行中", "处理中");
            }
            else
            {
                _checks.SetAll(CheckState.Running, "检测中");
                SetStatus(CheckState.Running, "正在诊断网络…", "正在检测网络适配器、网关、DNS 与互联网连接。", "诊断中", "检测中");
            }
        }

        private void LeaveBusyUi()
        {
            _btnDiagnose.Enabled = true;
            _btnRepair.Enabled = true;
            _btnCopy.Enabled = true;
            _btnSettings.Enabled = true;
            _activity.Active = false;
        }

        private void ApplyReport(DiagReport report)
        {
            if (report == null)
            {
                ApplyError("未获取到诊断结果。");
                return;
            }
            SetChecks(report);
            SetStatus(
                report.VerdictState,
                report.VerdictTitle,
                report.VerdictDetail,
                BadgeText(report.VerdictState),
                "检测时间 " + report.FinishedAt.ToString("HH:mm:ss"));
        }

        private void ApplyRepairOutcome(RepairOutcome outcome, DiagReport fallback)
        {
            if (outcome == null)
            {
                ApplyReport(fallback);
                return;
            }

            DiagReport after = outcome.AfterReport ?? fallback;
            switch (outcome.Kind)
            {
                case RepairOutcomeKind.Fixed:
                    SetChecks(after);
                    SetStatus(CheckState.Ok, "修复完成", "网络已恢复，可以正常上网。", "已修复", "完成时间 " + DateTime.Now.ToString("HH:mm:ss"));
                    break;
                case RepairOutcomeKind.RebootRequired:
                    _checks.SetAll(CheckState.Unknown, "待重启");
                    SetStatus(CheckState.Warn, "修复完成，请重启电脑", "已重置 Winsock 与 TCP/IP，重启后生效。", "需重启", "完成时间 " + DateTime.Now.ToString("HH:mm:ss"));
                    break;
                case RepairOutcomeKind.NotApplicable:
                    SetChecks(after);
                    SetStatus(CheckState.Warn, "需要手动处理", outcome.Message, "需处理", "完成时间 " + DateTime.Now.ToString("HH:mm:ss"));
                    break;
                default:
                    SetChecks(after);
                    SetStatus(CheckState.Fail, "修复未成功", outcome.Message, "未修复", "完成时间 " + DateTime.Now.ToString("HH:mm:ss"));
                    break;
            }
        }

        private void ApplyError(string message)
        {
            string text = string.IsNullOrEmpty(message) ? "未知错误" : message;
            AppendLogLine("操作失败: " + text);
            _checks.SetAll(CheckState.Fail, "失败");
            SetStatus(CheckState.Fail, "操作失败", "发生未预期错误，请点击“开始诊断”重试。", "失败", "—");
        }

        private void SetChecks(DiagReport report)
        {
            _checks.SetCheck(0, report.Adapter.State, report.Adapter.Value);
            _checks.SetCheck(1, report.Gateway.State, report.Gateway.Value);
            _checks.SetCheck(2, report.Dns.State, report.Dns.Value);
            _checks.SetCheck(3, report.Internet.State, report.Internet.Value);
        }

        private void SetStatus(CheckState state, string title, string detail, string badge, string time)
        {
            _glyph.State = state;
            _statusTitle.Text = title;
            _statusDetail.Text = detail;
            _badge.SetValue(badge, state);
            _timeLabel.Text = time;
        }

        private static string BadgeText(CheckState state)
        {
            switch (state)
            {
                case CheckState.Ok:
                    return "全部正常";
                case CheckState.Warn:
                    return "需要注意";
                case CheckState.Fail:
                    return "发现异常";
                case CheckState.Running:
                    return "诊断中";
                default:
                    return "等待诊断";
            }
        }

        private void ClearLog()
        {
            _logBuffer.Length = 0;
            _logBox.Clear();
        }

        private void AppendLogLine(string line)
        {
            if (line == null)
            {
                line = "";
            }
            string text;
            if (line.Length == 0)
            {
                text = "";
            }
            else if (line.StartsWith("  ", StringComparison.Ordinal))
            {
                text = line;
            }
            else
            {
                text = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + line;
            }

            _logBuffer.Append(text).Append("\r\n");
            _logBox.AppendText(text + "\r\n");
            _logBox.SelectionStart = _logBox.TextLength;
            _logBox.ScrollToCaret();
        }

        private void Post(Action action)
        {
            if (_closing || IsDisposed)
            {
                return;
            }
            try
            {
                if (InvokeRequired)
                {
                    if (!IsHandleCreated)
                    {
                        return;
                    }
                    BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void LogFromWorker(string line)
        {
            Post(delegate { AppendLogLine(line); });
        }

        private void UpdateCheckFromWorker(string key, CheckState state, string value)
        {
            if (key == "phase")
            {
                Post(delegate
                {
                    if (!_busy)
                    {
                        return;
                    }
                    if (value == "reset")
                    {
                        _checks.SetAll(CheckState.Running, "重置中");
                        SetStatus(CheckState.Running, "正在重置网络组件…", "正在重置 Winsock 与 TCP/IP，完成后需要重启电脑。", "进行中", "处理中");
                    }
                    else
                    {
                        _checks.SetAll(CheckState.Running, "修复中");
                        SetStatus(CheckState.Running, "正在修复网络…", "正在刷新 DNS、续租 IP 并复测，请稍候。", "进行中", "处理中");
                    }
                });
                return;
            }

            int index = -1;
            switch (key)
            {
                case "adapter":
                    index = 0;
                    break;
                case "gateway":
                    index = 1;
                    break;
                case "dns":
                    index = 2;
                    break;
                case "internet":
                    index = 3;
                    break;
            }
            if (index < 0)
            {
                return;
            }
            Post(delegate { _checks.SetCheck(index, state, value); });
        }

        private void CopyReport()
        {
            if (_logBuffer.Length == 0)
            {
                MessageBox.Show(this, "暂无诊断内容，请先点击“开始诊断”。", "复制报告", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string text = _logBuffer.ToString();
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    Clipboard.SetText(text);
                    _btnCopy.Text = "已复制";
                    Timer reset = new Timer();
                    reset.Interval = 1400;
                    reset.Tick += delegate
                    {
                        reset.Stop();
                        reset.Dispose();
                        if (!_closing && !IsDisposed)
                        {
                            _btnCopy.Text = "复制报告";
                        }
                    };
                    reset.Start();
                    return;
                }
                catch (ExternalException)
                {
                    System.Threading.Thread.Sleep(60);
                }
                catch (Exception)
                {
                    break;
                }
            }

            MessageBox.Show(this, "复制失败，请在诊断详情中手动选择文本复制。", "复制报告", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void OpenNetworkSettings()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("ms-settings:network-status");
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch
            {
                try
                {
                    ProcessStartInfo fallback = new ProcessStartInfo("control.exe", "ncpa.cpl");
                    fallback.UseShellExecute = true;
                    Process.Start(fallback);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "无法打开网络设置：" + ex.Message, "网络故障诊断修复", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                MessageBox.Show(
                    "程序遇到错误：" + e.Exception.Message + "\n\n请重新打开本工具。",
                    "网络故障诊断修复",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };

            bool autoRepair = false;
            if (args != null)
            {
                foreach (string arg in args)
                {
                    if (string.Equals(arg, "--repair", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(arg, "/repair", StringComparison.OrdinalIgnoreCase))
                    {
                        autoRepair = true;
                    }
                }
            }

            Application.Run(new MainForm(autoRepair));
        }
    }
}
