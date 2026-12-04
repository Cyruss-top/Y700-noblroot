using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace Y700FlashTool
{
	internal sealed class MainForm : Form
	{
		private readonly float dpiScale = 1f;

		private static readonly Color BgCanvas = Color.FromArgb(245, 247, 250);

		private static readonly Color BgCard = Color.White;

		private static readonly Color BorderGray = Color.FromArgb(229, 231, 235);

		private static readonly Color TextPrimary = Color.FromArgb(17, 24, 39);

		private static readonly Color TextSecondary = Color.FromArgb(75, 85, 99);

		private static readonly Color TextMuted = Color.FromArgb(107, 114, 128);

		private static readonly Color Emerald = Color.FromArgb(5, 150, 105);

		private static readonly Color EmeraldHover = Color.FromArgb(4, 120, 87);

		private static readonly Color EmeraldBg = Color.FromArgb(236, 253, 245);

		private static readonly Color EmeraldBorder = Color.FromArgb(167, 243, 208);

		private static readonly Color BlueAccent = Color.FromArgb(37, 99, 235);

		private static readonly Color BlueBg = Color.FromArgb(239, 246, 255);

		private static readonly Color BlueBorder = Color.FromArgb(191, 219, 254);

		private static readonly Color AmberAccent = Color.FromArgb(180, 83, 9);

		private static readonly Color AmberBg = Color.FromArgb(255, 251, 235);

		private static readonly Color AmberBorder = Color.FromArgb(253, 230, 138);

		private static readonly Color RedAccent = Color.FromArgb(185, 28, 28);

		private static readonly Color RedBg = Color.FromArgb(254, 242, 242);

		private static readonly Color RedBorder = Color.FromArgb(254, 202, 202);

		private int currentStep;

		private readonly bool[] stepCompleted = new bool[5];

		private bool isBusy;

		private bool isPolling;

		private bool logExpanded;

		private string customOfficialDir;

		private string customArchivePath;

		private OfficialPackageInfo cachedOfficial;

		private ArchiveInfo cachedArchive;

		private AdbDeviceInfo cachedAdb;

		private List<EdlPortInfo> cachedPorts = new List<EdlPortInfo>();

		private System.Windows.Forms.Timer pollTimer;

		private Label lblTopPill;

		private readonly Panel[] stepTabPanels = new Panel[5];

		private readonly Label[] stepTabLabels = new Label[5];

		private readonly Panel[] stepTabUnderlines = new Panel[5];

		private readonly Panel[] stepPages = new Panel[5];

		private Panel logDrawerPanel;

		private TextBox txtLog;

		private Button btnToggleLog;

		private Button btnPrev;

		private Button btnNext;

		private Button btnHelp;

		private Panel s1Banner;

		private Label s1BannerTitle;

		private Label s1BannerDesc;

		private Button s1BtnPrimary;

		private Button s1BtnBrowseZip;

		private Button s1BtnBrowseDir;

		private Button s1BtnCopyUrl;

		private Button s1BtnCopyPwd;

		private ProgressBar s1Progress;

		private Label s1ProgressLabel;

		private Panel s2Banner;

		private Label s2BannerTitle;

		private Label s2BannerDesc;

		private Label s2ValModel;

		private Label s2ValSys;

		private Label s2ValBl;

		private Label s2ValSlot;

		private Button s2BtnRefresh;

		private Panel s3Banner;

		private Label s3BannerTitle;

		private Label s3BannerDesc;

		private ComboBox s3CmbPort;

		private Button s3BtnRefreshPort;

		private Button s3BtnFlash;

		private ProgressBar s3Progress;

		private Label s3ProgressLabel;

		private Panel s3PostTip;

		private Panel s4Banner;

		private Label s4BannerTitle;

		private Label s4BannerDesc;

		private ComboBox s4CmbPort;

		private Button s4BtnRefreshPort;

		private Button s4BtnFlash;

		private ProgressBar s4Progress;

		private Label s4ProgressLabel;

		private Panel s4PostTip;

		private Panel s5Banner;

		private Label s5BannerTitle;

		private Label s5BannerDesc;

		private Label s5ValSys;

		private Label s5ValKernel;

		private Label s5ValBl;

		private Label s5ValKsu;

		private Button s5BtnVerify;

		private Button s5BtnInstallKsu;

		private int S(int v)
		{
			return (int)Math.Round((float)v * dpiScale);
		}

		private Point Pt(int x, int y)
		{
			return new Point(S(x), S(y));
		}

		private Size Sz(int w, int h)
		{
			return new Size(S(w), S(h));
		}

		private Padding Pad(int l, int t, int r, int b)
		{
			return new Padding(S(l), S(t), S(r), S(b));
		}

		public MainForm()
		{
			base.AutoScaleMode = AutoScaleMode.None;
			using (Graphics graphics = CreateGraphics())
			{
				dpiScale = Math.Max(1f, graphics.DpiX / 96f);
			}
			Text = "Y700 五代免解BL 一键刷机工具 v2.0";
			base.ClientSize = Sz(940, 650);
			MinimumSize = base.Size;
			base.StartPosition = FormStartPosition.CenterScreen;
			BackColor = BgCanvas;
			Font = new Font("Microsoft YaHei UI", 9.5f);
			base.FormBorderStyle = FormBorderStyle.FixedSingle;
			base.MaximizeBox = false;
			DoubleBuffered = true;
			try
			{
				base.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
			}
			catch
			{
			}
			BuildLayout();
			SetStep(0);
			pollTimer = new System.Windows.Forms.Timer();
			pollTimer.Interval = 1800;
			pollTimer.Tick += delegate
			{
				TriggerBackgroundPoll();
			};
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			AppendLog("[启动] Y700 五代免解BL 一键刷机工具 v2.0  (闲鱼：菠萝味的鱼)");
			AppendLog("[目录] 工具包根目录：" + Config.KitDir);
			if (!Config.HasRequiredRootFiles())
			{
				AppendLog("[警告] 02_root_files 目录缺少必要镜像，请检查工具包完整性。");
			}
			TriggerBackgroundPoll();
			pollTimer.Start();
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			if (isBusy)
			{
				DialogResult dialogResult = MessageBox.Show("当前正在执行刷机或解压操作，强行关闭可能导致写入中断或设备变砖！\n确定仍要退出吗？", "危险操作警告", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2);
				if (dialogResult != DialogResult.Yes)
				{
					e.Cancel = true;
					return;
				}
			}
			if (pollTimer != null)
			{
				pollTimer.Stop();
			}
			base.OnFormClosing(e);
		}

		private void BuildLayout()
		{
			Panel panel = new Panel();
			panel.Dock = DockStyle.Top;
			panel.Height = S(78);
			panel.BackColor = BgCard;
			Panel panel2 = panel;
			Label label = new Label();
			label.Text = "Y700 五代免解BL 一键刷机工具  v2.0";
			label.Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold);
			label.ForeColor = TextPrimary;
			label.AutoSize = true;
			label.Location = Pt(24, 12);
			Label value = label;
			Label label2 = new Label();
			label2.Text = "适配机型：联想拯救者 Y700 五代 (TB323FU)  ·  免解BL 线刷 088 + KernelSU Root + 免黄字";
			label2.Font = new Font("Microsoft YaHei UI", 8.8f);
			label2.ForeColor = TextMuted;
			label2.AutoSize = true;
			label2.Location = Pt(25, 46);
			Label value2 = label2;
			lblTopPill = new Label
			{
				Text = "正在检测环境...",
				AutoSize = false,
				Size = Sz(230, 34),
				Location = new Point(base.ClientSize.Width - S(254), S(22)),
				Anchor = (AnchorStyles.Top | AnchorStyles.Right),
				TextAlign = ContentAlignment.MiddleCenter,
				Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold),
				BackColor = Color.FromArgb(243, 244, 246),
				ForeColor = TextSecondary
			};
			lblTopPill.Paint += delegate(object s, PaintEventArgs pe)
			{
				ControlPaint.DrawBorder(pe.Graphics, lblTopPill.ClientRectangle, BorderGray, ButtonBorderStyle.Solid);
			};
			panel2.Controls.Add(value);
			panel2.Controls.Add(value2);
			panel2.Controls.Add(lblTopPill);
			Panel panel3 = new Panel();
			panel3.Dock = DockStyle.Top;
			panel3.Height = 1;
			panel3.BackColor = BorderGray;
			Panel value3 = panel3;
			Panel panel4 = new Panel();
			panel4.Dock = DockStyle.Top;
			panel4.Height = S(52);
			panel4.BackColor = BgCard;
			panel4.Padding = Pad(12, 0, 12, 0);
			Panel panel5 = panel4;
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
			tableLayoutPanel.Dock = DockStyle.Fill;
			tableLayoutPanel.ColumnCount = 5;
			tableLayoutPanel.RowCount = 1;
			tableLayoutPanel.BackColor = BgCard;
			tableLayoutPanel.Margin = new Padding(0);
			tableLayoutPanel.Padding = new Padding(0);
			TableLayoutPanel tableLayoutPanel2 = tableLayoutPanel;
			for (int i = 0; i < 5; i++)
			{
				tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
			}
			tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			string[] array = new string[5] { "① 准备固件", "② 检查机型", "③ 刷 088 整包", "④ 刷入 Root", "⑤ 验证与收尾" };
			for (int j = 0; j < 5; j++)
			{
				int idx = j;
				Panel panel6 = new Panel();
				panel6.Dock = DockStyle.Fill;
				panel6.Margin = new Padding(0);
				panel6.BackColor = BgCard;
				panel6.Cursor = Cursors.Hand;
				Panel panel7 = panel6;
				Label label3 = new Label();
				label3.Text = array[j];
				label3.Dock = DockStyle.Fill;
				label3.TextAlign = ContentAlignment.MiddleCenter;
				label3.Font = new Font("Microsoft YaHei UI", 9.5f);
				label3.ForeColor = TextMuted;
				label3.Cursor = Cursors.Hand;
				Label label4 = label3;
				Panel panel8 = new Panel();
				panel8.Dock = DockStyle.Bottom;
				panel8.Height = S(3);
				panel8.BackColor = Color.Transparent;
				Panel panel9 = panel8;
				EventHandler value4 = delegate
				{
					if (!isBusy)
					{
						SetStep(idx);
					}
				};
				panel7.Click += value4;
				label4.Click += value4;
				panel7.Controls.Add(label4);
				panel7.Controls.Add(panel9);
				tableLayoutPanel2.Controls.Add(panel7, j, 0);
				stepTabPanels[j] = panel7;
				stepTabLabels[j] = label4;
				stepTabUnderlines[j] = panel9;
			}
			panel5.Controls.Add(tableLayoutPanel2);
			Panel panel10 = new Panel();
			panel10.Dock = DockStyle.Top;
			panel10.Height = 1;
			panel10.BackColor = BorderGray;
			Panel value5 = panel10;
			Panel panel11 = new Panel();
			panel11.Dock = DockStyle.Bottom;
			panel11.Height = S(60);
			panel11.BackColor = BgCard;
			Panel panel12 = panel11;
			Panel panel13 = new Panel();
			panel13.Dock = DockStyle.Bottom;
			panel13.Height = 1;
			panel13.BackColor = BorderGray;
			Panel value6 = panel13;
			btnHelp = CreateSecondaryButton("教程 / 救砖助手", 148, 36);
			btnHelp.Location = Pt(22, 12);
			btnHelp.Click += delegate
			{
				using (HelpDialog helpDialog = new HelpDialog(0))
				{
					helpDialog.ShowDialog(this);
				}
			};
			btnToggleLog = CreateSecondaryButton("展开详细日志", 132, 36);
			btnToggleLog.Location = Pt(180, 12);
			btnToggleLog.Click += delegate
			{
				ToggleLogDrawer();
			};
			Label label5 = new Label();
			label5.Text = "闲鱼：菠萝味的鱼";
			label5.AutoSize = true;
			label5.ForeColor = TextMuted;
			label5.Font = new Font("Microsoft YaHei UI", 8.8f);
			label5.Location = Pt(326, 20);
			Label value7 = label5;
			btnNext = CreatePrimaryButton("下一步", 112, 36);
			btnNext.Location = new Point(base.ClientSize.Width - S(134), S(12));
			btnNext.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			btnNext.Click += delegate
			{
				if (!isBusy && currentStep < 4)
				{
					SetStep(currentStep + 1);
				}
			};
			btnPrev = CreateSecondaryButton("上一步", 96, 36);
			btnPrev.Location = new Point(base.ClientSize.Width - S(242), S(12));
			btnPrev.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			btnPrev.Click += delegate
			{
				if (!isBusy && currentStep > 0)
				{
					SetStep(currentStep - 1);
				}
			};
			panel12.Controls.Add(btnHelp);
			panel12.Controls.Add(btnToggleLog);
			panel12.Controls.Add(value7);
			panel12.Controls.Add(btnPrev);
			panel12.Controls.Add(btnNext);
			logDrawerPanel = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = S(160),
				BackColor = Color.FromArgb(248, 250, 252),
				Padding = Pad(22, 6, 22, 10),
				Visible = false
			};
			Panel panel14 = new Panel();
			panel14.Dock = DockStyle.Top;
			panel14.Height = S(30);
			panel14.BackColor = Color.Transparent;
			Panel panel15 = panel14;
			Label label6 = new Label();
			label6.Text = "运行日志（排错时可复制给开发者）";
			label6.ForeColor = TextSecondary;
			label6.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);
			label6.AutoSize = true;
			label6.Location = Pt(0, 5);
			Label value8 = label6;
			Button button = CreateSecondaryButton("清空", 64, 24);
			button.Font = new Font("Microsoft YaHei UI", 8.2f);
			button.Location = new Point(base.ClientSize.Width - S(108), S(3));
			button.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			button.Click += delegate
			{
				txtLog.Clear();
			};
			Button button2 = CreateSecondaryButton("复制日志", 88, 24);
			button2.Font = new Font("Microsoft YaHei UI", 8.2f);
			button2.Location = new Point(base.ClientSize.Width - S(204), S(3));
			button2.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			button2.Click += delegate
			{
				try
				{
					if (!string.IsNullOrEmpty(txtLog.Text))
					{
						Clipboard.SetText(txtLog.Text);
					}
				}
				catch
				{
				}
			};
			panel15.Controls.Add(value8);
			panel15.Controls.Add(button2);
			panel15.Controls.Add(button);
			txtLog = new TextBox
			{
				Dock = DockStyle.Fill,
				Multiline = true,
				ReadOnly = true,
				ScrollBars = ScrollBars.Vertical,
				BackColor = Color.White,
				ForeColor = TextPrimary,
				Font = new Font("Consolas", 8.8f),
				BorderStyle = BorderStyle.FixedSingle
			};
			logDrawerPanel.Controls.Add(txtLog);
			logDrawerPanel.Controls.Add(panel15);
			Panel panel16 = new Panel();
			panel16.Dock = DockStyle.Fill;
			panel16.BackColor = BgCanvas;
			panel16.Padding = Pad(22, 16, 22, 16);
			Panel panel17 = panel16;
			stepPages[0] = BuildStep1Panel();
			stepPages[1] = BuildStep2Panel();
			stepPages[2] = BuildStep3Panel();
			stepPages[3] = BuildStep4Panel();
			stepPages[4] = BuildStep5Panel();
			for (int k = 0; k < 5; k++)
			{
				stepPages[k].Dock = DockStyle.Fill;
				stepPages[k].Visible = false;
				panel17.Controls.Add(stepPages[k]);
			}
			base.Controls.Add(panel17);
			base.Controls.Add(logDrawerPanel);
			base.Controls.Add(value6);
			base.Controls.Add(panel12);
			base.Controls.Add(value5);
			base.Controls.Add(panel5);
			base.Controls.Add(value3);
			base.Controls.Add(panel2);
		}

		private Panel CreateCardPanel(int x, int y, int w, int h)
		{
			Panel p = new Panel
			{
				Location = Pt(x, y),
				Size = Sz(w, h),
				BackColor = BgCard
			};
			p.Paint += delegate(object s, PaintEventArgs pe)
			{
				Color color = ((p.Tag is Color) ? ((Color)p.Tag) : BorderGray);
				ControlPaint.DrawBorder(pe.Graphics, p.ClientRectangle, color, ButtonBorderStyle.Solid);
			};
			return p;
		}

		private Panel CreateAlertBanner(int x, int y, int w, int h, out Label titleLbl, out Label descLbl)
		{
			Panel p = new Panel
			{
				Location = Pt(x, y),
				Size = Sz(w, h),
				BackColor = BlueBg
			};
			p.Paint += delegate(object s, PaintEventArgs pe)
			{
				Color color = ((p.Tag is Color) ? ((Color)p.Tag) : BorderGray);
				ControlPaint.DrawBorder(pe.Graphics, p.ClientRectangle, color, ButtonBorderStyle.Solid);
			};
			titleLbl = new Label
			{
				Location = Pt(16, 12),
				Size = Sz(w - 32, 26),
				Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold),
				ForeColor = BlueAccent,
				AutoEllipsis = true,
				Text = "正在检查..."
			};
			descLbl = new Label
			{
				Location = Pt(16, 40),
				Size = Sz(w - 32, h - 48),
				Font = new Font("Microsoft YaHei UI", 9f),
				ForeColor = TextSecondary,
				AutoEllipsis = true,
				Text = ""
			};
			p.Controls.Add(titleLbl);
			p.Controls.Add(descLbl);
			return p;
		}

		private static void StyleBanner(Panel banner, Label title, Color bg, Color border, Color fg)
		{
			banner.BackColor = bg;
			title.ForeColor = fg;
			banner.Tag = border;
			banner.Invalidate();
		}

		private Button CreatePrimaryButton(string text, int w, int h)
		{
			Button button = new Button();
			button.Text = text;
			button.Size = Sz(w, h);
			button.FlatStyle = FlatStyle.Flat;
			button.BackColor = Emerald;
			button.ForeColor = Color.White;
			button.Font = new Font("Microsoft YaHei UI", 9.8f, FontStyle.Bold);
			button.Cursor = Cursors.Hand;
			Button button2 = button;
			button2.FlatAppearance.BorderSize = 0;
			button2.FlatAppearance.MouseOverBackColor = EmeraldHover;
			return button2;
		}

		private Button CreateSecondaryButton(string text, int w, int h)
		{
			Button button = new Button();
			button.Text = text;
			button.Size = Sz(w, h);
			button.FlatStyle = FlatStyle.Flat;
			button.BackColor = Color.FromArgb(249, 250, 251);
			button.ForeColor = TextSecondary;
			button.Font = new Font("Microsoft YaHei UI", 9f);
			button.Cursor = Cursors.Hand;
			Button button2 = button;
			button2.FlatAppearance.BorderSize = 1;
			button2.FlatAppearance.BorderColor = BorderGray;
			return button2;
		}

		private Panel BuildStep1Panel()
		{
			Panel panel = CreateCardPanel(0, 0, 896, 428);
			Label label = new Label();
			label.Text = "第 1 步：准备 088 官方线刷固件包";
			label.Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold);
			label.ForeColor = TextPrimary;
			label.AutoSize = true;
			label.Location = Pt(26, 18);
			Label value = label;
			Label label2 = new Label();
			label2.Text = "工具会自动扫描本地目录与系统下载文件夹；如未下载，可直接调用 NDM 断点续传并免密自动解压。";
			label2.Font = new Font("Microsoft YaHei UI", 9.2f);
			label2.ForeColor = TextSecondary;
			label2.Location = Pt(26, 48);
			label2.Size = Sz(844, 24);
			Label value2 = label2;
			s1Banner = CreateAlertBanner(26, 80, 844, 92, out s1BannerTitle, out s1BannerDesc);
			s1BtnPrimary = CreatePrimaryButton("用 NDM 一键下载 088 官方包 (9.5GB)", 340, 44);
			s1BtnPrimary.Location = Pt(26, 188);
			s1BtnPrimary.Click += OnStep1PrimaryClick;
			s1BtnBrowseZip = CreateSecondaryButton("选择已有 .7z 压缩包", 182, 36);
			s1BtnBrowseZip.Location = Pt(380, 192);
			s1BtnBrowseZip.Click += OnBrowseArchiveClick;
			s1BtnBrowseDir = CreateSecondaryButton("选择已解压文件夹", 172, 36);
			s1BtnBrowseDir.Location = Pt(574, 192);
			s1BtnBrowseDir.Click += OnBrowseOfficialDirClick;
			s1Progress = new ProgressBar
			{
				Location = Pt(26, 242),
				Size = Sz(844, 18),
				Minimum = 0,
				Maximum = 100,
				Visible = false
			};
			s1ProgressLabel = new Label
			{
				Location = Pt(26, 264),
				Size = Sz(844, 22),
				ForeColor = TextSecondary,
				Font = new Font("Microsoft YaHei UI", 8.8f),
				Visible = false
			};
			Panel panel2 = CreateCardPanel(26, 294, 844, 108);
			panel2.BackColor = Color.FromArgb(249, 250, 251);
			Label label3 = new Label();
			label3.Location = Pt(16, 12);
			label3.Size = Sz(566, 84);
			label3.ForeColor = TextSecondary;
			label3.Font = new Font("Microsoft YaHei UI", 8.8f);
			label3.Text = "下载说明：\r\n1. 点击上方按钮会自动启动 NeatDM 并填入直链（同时已复制到剪贴板）。\r\n2. 建议将文件保存到 03_088_official 或系统“下载”目录，下完本工具会自动发现并提示免密解压。";
			Label value3 = label3;
			s1BtnCopyUrl = CreateSecondaryButton("复制下载直链", 120, 34);
			s1BtnCopyUrl.Location = Pt(600, 36);
			s1BtnCopyUrl.Click += delegate
			{
				try
				{
					Clipboard.SetText("https://zsk-cdn.lenovows.com/%E7%9F%A5%E8%AF%86%E5%BA%93/Flash_tool_image/TB323_ZUXOS_2.0.12.088_Tool.7z");
					MessageBox.Show("已复制 088 官方包下载链接到剪贴板。", "已复制", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
				}
				catch
				{
				}
			};
			s1BtnCopyPwd = CreateSecondaryButton("复制密码", 96, 34);
			s1BtnCopyPwd.Location = Pt(732, 36);
			s1BtnCopyPwd.Click += delegate
			{
				try
				{
					Clipboard.SetText("FC(fv:SknR");
					MessageBox.Show("已复制解压密码：FC(fv:SknR", "已复制", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
				}
				catch
				{
				}
			};
			panel2.Controls.Add(value3);
			panel2.Controls.Add(s1BtnCopyUrl);
			panel2.Controls.Add(s1BtnCopyPwd);
			panel.Controls.Add(value);
			panel.Controls.Add(value2);
			panel.Controls.Add(s1Banner);
			panel.Controls.Add(s1BtnPrimary);
			panel.Controls.Add(s1BtnBrowseZip);
			panel.Controls.Add(s1BtnBrowseDir);
			panel.Controls.Add(s1Progress);
			panel.Controls.Add(s1ProgressLabel);
			panel.Controls.Add(panel2);
			return panel;
		}

		private Panel BuildStep2Panel()
		{
			Panel panel = CreateCardPanel(0, 0, 896, 428);
			Label label = new Label();
			label.Text = "第 2 步：连接平板检验机型（防刷错变砖）";
			label.Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold);
			label.ForeColor = TextPrimary;
			label.AutoSize = true;
			label.Location = Pt(26, 18);
			Label value = label;
			Label label2 = new Label();
			label2.Text = "平板开机进系统 → 设置-关于平板-版本号连点7次 → 开发者选项打开 USB 调试 → 插线并在平板点【允许】。";
			label2.Font = new Font("Microsoft YaHei UI", 9.2f);
			label2.ForeColor = TextSecondary;
			label2.Location = Pt(26, 48);
			label2.Size = Sz(844, 24);
			Label value2 = label2;
			s2Banner = CreateAlertBanner(26, 80, 844, 92, out s2BannerTitle, out s2BannerDesc);
			Panel panel2 = CreateCardPanel(26, 184, 844, 152);
			panel2.BackColor = Color.FromArgb(249, 250, 251);
			s2ValModel = AddKeyValueRow(panel2, 18, 16, "设备型号（必须为 TB323FU）", "等待连接...");
			s2ValSys = AddKeyValueRow(panel2, 18, 48, "当前系统版本", "-");
			s2ValBl = AddKeyValueRow(panel2, 18, 80, "Bootloader 状态", "-");
			s2ValSlot = AddKeyValueRow(panel2, 18, 112, "当前启动槽位（需为 _a）", "-");
			s2BtnRefresh = CreateSecondaryButton("立即重新检测 ADB", 176, 38);
			s2BtnRefresh.Location = Pt(26, 352);
			s2BtnRefresh.Click += delegate
			{
				TriggerBackgroundPoll();
			};
			Label label3 = new Label();
			label3.Text = "提示：程序每 2 秒自动检测一次；若确认是 TB323FU 且已在 088 系统，可直接点右下角下一步。";
			label3.ForeColor = TextMuted;
			label3.Font = new Font("Microsoft YaHei UI", 8.8f);
			label3.Location = Pt(214, 360);
			label3.Size = Sz(656, 24);
			Label value3 = label3;
			panel.Controls.Add(value);
			panel.Controls.Add(value2);
			panel.Controls.Add(s2Banner);
			panel.Controls.Add(panel2);
			panel.Controls.Add(s2BtnRefresh);
			panel.Controls.Add(value3);
			return panel;
		}

		private Label AddKeyValueRow(Panel host, int x, int y, string key, string initialVal)
		{
			Label label = new Label();
			label.Text = key + "：";
			label.Location = Pt(x, y);
			label.Size = Sz(220, 24);
			label.ForeColor = TextSecondary;
			label.Font = new Font("Microsoft YaHei UI", 9.2f);
			Label value = label;
			Label label2 = new Label();
			label2.Text = initialVal;
			label2.Location = Pt(x + 224, y);
			label2.Size = Sz(580, 24);
			label2.ForeColor = TextPrimary;
			label2.AutoEllipsis = true;
			label2.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold);
			Label label3 = label2;
			host.Controls.Add(value);
			host.Controls.Add(label3);
			return label3;
		}

		private Panel BuildStep3Panel()
		{
			Panel panel = CreateCardPanel(0, 0, 896, 428);
			Label label = new Label();
			label.Text = "第 3 步：线刷官方 088 整包（全量写入并清空数据）";
			label.Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold);
			label.ForeColor = TextPrimary;
			label.AutoSize = true;
			label.Location = Pt(26, 18);
			Label value = label;
			Label label2 = new Label();
			label2.Text = "平板完全关机 → 按住【音量+】不松开 → 数据线插平板长边 USB 口 → 等下方亮绿灯显示 9008 端口。";
			label2.Font = new Font("Microsoft YaHei UI", 9.2f);
			label2.ForeColor = TextSecondary;
			label2.Location = Pt(26, 48);
			label2.Size = Sz(844, 24);
			Label value2 = label2;
			s3Banner = CreateAlertBanner(26, 80, 844, 88, out s3BannerTitle, out s3BannerDesc);
			Label label3 = new Label();
			label3.Text = "9008 端口：";
			label3.Location = Pt(26, 188);
			label3.Size = Sz(92, 26);
			label3.ForeColor = TextPrimary;
			label3.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
			Label value3 = label3;
			s3CmbPort = new ComboBox
			{
				Location = Pt(122, 185),
				Size = Sz(310, 30),
				DropDownStyle = ComboBoxStyle.DropDownList
			};
			s3BtnRefreshPort = CreateSecondaryButton("刷新端口", 96, 32);
			s3BtnRefreshPort.Location = Pt(442, 184);
			s3BtnRefreshPort.Click += delegate
			{
				TriggerBackgroundPoll();
			};
			s3BtnFlash = CreatePrimaryButton("开始刷写 088 官方整包（约 5-8 分钟）", 316, 44);
			s3BtnFlash.Location = Pt(554, 178);
			s3BtnFlash.Click += OnFlash088Click;
			s3Progress = new ProgressBar
			{
				Location = Pt(26, 234),
				Size = Sz(844, 20),
				Minimum = 0,
				Maximum = 100
			};
			s3ProgressLabel = new Label
			{
				Location = Pt(26, 260),
				Size = Sz(844, 22),
				ForeColor = TextSecondary,
				Font = new Font("Microsoft YaHei UI", 9f),
				Text = "等待进入 9008 模式（注意：刷整包会清空平板全部数据，刷写期间请勿拔线）。"
			};
			s3PostTip = CreateCardPanel(26, 290, 844, 120);
			s3PostTip.BackColor = AmberBg;
			s3PostTip.Tag = AmberBorder;
			Label label4 = new Label();
			label4.Location = Pt(16, 10);
			label4.Size = Sz(812, 100);
			label4.ForeColor = TextPrimary;
			label4.Font = new Font("Microsoft YaHei UI", 8.8f);
			label4.Text = "【刷完 088 整包后首启必看】\r\n1. 首次开机 1-3 分钟，出现初始设置页请【全程跳过 WiFi / 账号 / 密码】，进桌面确认版本号 = 2.0.12.088。\r\n2. 若停在 Recovery 提示 fs_mgr_mount_all：音量键选 Factory data reset → 电源键确认格式化一次即可开机。\r\n3. 确认能进桌面后，再次【完全关机 → 按住音量+ 插线进 9008】，点右下角下一步刷入 Root。";
			Label value4 = label4;
			s3PostTip.Controls.Add(value4);
			panel.Controls.Add(value);
			panel.Controls.Add(value2);
			panel.Controls.Add(s3Banner);
			panel.Controls.Add(value3);
			panel.Controls.Add(s3CmbPort);
			panel.Controls.Add(s3BtnRefreshPort);
			panel.Controls.Add(s3BtnFlash);
			panel.Controls.Add(s3Progress);
			panel.Controls.Add(s3ProgressLabel);
			panel.Controls.Add(s3PostTip);
			return panel;
		}

		private Panel BuildStep4Panel()
		{
			Panel panel = CreateCardPanel(0, 0, 896, 428);
			Label label = new Label();
			label.Text = "第 4 步：刷入 Root 补丁与免黄字 EFI（约 1 分钟）";
			label.Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold);
			label.ForeColor = TextPrimary;
			label.AutoSize = true;
			label.Location = Pt(26, 18);
			Label value = label;
			Label label2 = new Label();
			label2.Text = "前置：已能正常开机进入 088 系统。请先完全关机 → 按住【音量+】插线进 9008 → 点击开始写入。";
			label2.Font = new Font("Microsoft YaHei UI", 9.2f);
			label2.ForeColor = TextSecondary;
			label2.Location = Pt(26, 48);
			label2.Size = Sz(844, 24);
			Label value2 = label2;
			s4Banner = CreateAlertBanner(26, 80, 844, 88, out s4BannerTitle, out s4BannerDesc);
			Label label3 = new Label();
			label3.Text = "9008 端口：";
			label3.Location = Pt(26, 188);
			label3.Size = Sz(92, 26);
			label3.ForeColor = TextPrimary;
			label3.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
			Label value3 = label3;
			s4CmbPort = new ComboBox
			{
				Location = Pt(122, 185),
				Size = Sz(310, 30),
				DropDownStyle = ComboBoxStyle.DropDownList
			};
			s4BtnRefreshPort = CreateSecondaryButton("刷新端口", 96, 32);
			s4BtnRefreshPort.Location = Pt(442, 184);
			s4BtnRefreshPort.Click += delegate
			{
				TriggerBackgroundPoll();
			};
			s4BtnFlash = CreatePrimaryButton("开始刷入 Root + 免黄字", 316, 44);
			s4BtnFlash.Location = Pt(554, 178);
			s4BtnFlash.Click += OnFlashRootClick;
			s4Progress = new ProgressBar
			{
				Location = Pt(26, 234),
				Size = Sz(844, 20),
				Minimum = 0,
				Maximum = 100
			};
			s4ProgressLabel = new Label
			{
				Location = Pt(26, 260),
				Size = Sz(844, 22),
				ForeColor = TextSecondary,
				Font = new Font("Microsoft YaHei UI", 9f),
				Text = "仅写入 init_boot_a (y7005ksu.img) 与 efisp (免黄字)，不改动系统分区。"
			};
			s4PostTip = CreateCardPanel(26, 290, 844, 120);
			s4PostTip.BackColor = EmeraldBg;
			s4PostTip.Tag = EmeraldBorder;
			Label label4 = new Label();
			label4.Location = Pt(16, 12);
			label4.Size = Sz(812, 96);
			label4.ForeColor = TextPrimary;
			label4.Font = new Font("Microsoft YaHei UI", 8.8f);
			label4.Text = "【刷完 Root 后的检查指引】\r\n1. 写入成功后平板会自动重启，请观察开机画面底部：没有黄色小字即表示 efisp 生效。\r\n2. 进系统打开 USB 调试后，点击右下角【下一步】，即可一键验证 Root 状态并自动安装 KSU 管理器。\r\n3. 若极端情况卡开机/Recovery，切回第 ③ 步进 9008 重刷官方 088 即可完全恢复。";
			Label value4 = label4;
			s4PostTip.Controls.Add(value4);
			panel.Controls.Add(value);
			panel.Controls.Add(value2);
			panel.Controls.Add(s4Banner);
			panel.Controls.Add(value3);
			panel.Controls.Add(s4CmbPort);
			panel.Controls.Add(s4BtnRefreshPort);
			panel.Controls.Add(s4BtnFlash);
			panel.Controls.Add(s4Progress);
			panel.Controls.Add(s4ProgressLabel);
			panel.Controls.Add(s4PostTip);
			return panel;
		}

		private Panel BuildStep5Panel()
		{
			Panel panel = CreateCardPanel(0, 0, 896, 428);
			Label label = new Label();
			label.Text = "第 5 步：验证 Root 结果并安装 KSU 管理器";
			label.Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold);
			label.ForeColor = TextPrimary;
			label.AutoSize = true;
			label.Location = Pt(26, 18);
			Label value = label;
			Label label2 = new Label();
			label2.Text = "平板已开机并开启 USB 调试后，点击下方按钮一键体检并安装 KSU管理器.apk。";
			label2.Font = new Font("Microsoft YaHei UI", 9.2f);
			label2.ForeColor = TextSecondary;
			label2.Location = Pt(26, 48);
			label2.Size = Sz(844, 24);
			Label value2 = label2;
			s5Banner = CreateAlertBanner(26, 80, 844, 88, out s5BannerTitle, out s5BannerDesc);
			Panel panel2 = CreateCardPanel(26, 180, 844, 146);
			panel2.BackColor = Color.FromArgb(249, 250, 251);
			s5ValSys = AddKeyValueRow(panel2, 18, 14, "系统版本", "-");
			s5ValKernel = AddKeyValueRow(panel2, 18, 46, "内核版本", "-");
			s5ValBl = AddKeyValueRow(panel2, 18, 78, "Bootloader 状态", "-");
			s5ValKsu = AddKeyValueRow(panel2, 18, 110, "KernelSU 内核模块", "-");
			s5BtnVerify = CreatePrimaryButton("一键体检验证", 182, 42);
			s5BtnVerify.Location = Pt(26, 344);
			s5BtnVerify.Click += OnVerifyClick;
			s5BtnInstallKsu = CreateSecondaryButton("一键安装 KSU管理器.apk", 224, 42);
			s5BtnInstallKsu.Location = Pt(222, 344);
			s5BtnInstallKsu.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
			s5BtnInstallKsu.Click += OnInstallKsuClick;
			Label label3 = new Label();
			label3.Location = Pt(462, 340);
			label3.Size = Sz(408, 66);
			label3.ForeColor = AmberAccent;
			label3.Font = new Font("Microsoft YaHei UI", 8.5f);
			label3.Text = "※ 保 Root 必守规则：\r\n1) 立刻关闭系统自动更新（OTA 会覆盖 init_boot 丢 root）\r\n2) 不要恢复出厂设置，也不要再刷官方整包";
			Label value3 = label3;
			panel.Controls.Add(value);
			panel.Controls.Add(value2);
			panel.Controls.Add(s5Banner);
			panel.Controls.Add(panel2);
			panel.Controls.Add(s5BtnVerify);
			panel.Controls.Add(s5BtnInstallKsu);
			panel.Controls.Add(value3);
			return panel;
		}

		public void SetStep(int step)
		{
			if (step >= 0 && step <= 4)
			{
				currentStep = step;
				for (int i = 0; i < 5; i++)
				{
					stepPages[i].Visible = i == step;
					bool flag = i == step;
					bool flag2 = stepCompleted[i];
					stepTabLabels[i].Font = new Font("Microsoft YaHei UI", 9.5f, flag ? FontStyle.Bold : FontStyle.Regular);
					stepTabLabels[i].ForeColor = (flag ? Emerald : (flag2 ? Color.FromArgb(16, 185, 129) : TextMuted));
					stepTabUnderlines[i].BackColor = (flag ? Emerald : Color.Transparent);
					string stepBaseTitle = GetStepBaseTitle(i);
					stepTabLabels[i].Text = ((flag2 && !flag) ? ("✓ " + stepBaseTitle.Substring(2)) : stepBaseTitle);
				}
				btnPrev.Enabled = step > 0 && !isBusy;
				btnNext.Enabled = step < 4 && !isBusy;
				btnNext.Text = ((step == 4) ? "已完成" : "下一步");
				TriggerBackgroundPoll();
			}
		}

		private static string GetStepBaseTitle(int i)
		{
			switch (i)
			{
			case 0:
				return "① 准备固件";
			case 1:
				return "② 检查机型";
			case 2:
				return "③ 刷 088 整包";
			case 3:
				return "④ 刷入 Root";
			default:
				return "⑤ 验证与收尾";
			}
		}

		private void ToggleLogDrawer()
		{
			logExpanded = !logExpanded;
			logDrawerPanel.Visible = logExpanded;
			btnToggleLog.Text = (logExpanded ? "收起详细日志" : "展开详细日志");
			Size clientSize = (logExpanded ? Sz(940, 810) : Sz(940, 650));
			MinimumSize = Size.Empty;
			base.ClientSize = clientSize;
			MinimumSize = base.Size;
		}

		private void AppendLog(string line)
		{
			if (base.IsDisposed)
			{
				return;
			}
			if (base.InvokeRequired)
			{
				try
				{
					BeginInvoke(new Action<string>(AppendLog), line);
					return;
				}
				catch
				{
					return;
				}
			}
			string text = DateTime.Now.ToString("HH:mm:ss");
			txtLog.AppendText("[" + text + "] " + line + "\r\n");
		}

		private void SetBusy(bool busy, string pillText)
		{
			isBusy = busy;
			btnPrev.Enabled = !busy && currentStep > 0;
			btnNext.Enabled = !busy && currentStep < 4;
			s1BtnPrimary.Enabled = !busy;
			s1BtnBrowseZip.Enabled = !busy;
			s1BtnBrowseDir.Enabled = !busy;
			s3BtnFlash.Enabled = !busy;
			s4BtnFlash.Enabled = !busy;
			s5BtnVerify.Enabled = !busy;
			s5BtnInstallKsu.Enabled = !busy;
			if (!string.IsNullOrEmpty(pillText))
			{
				lblTopPill.Text = pillText;
				lblTopPill.BackColor = BlueBg;
				lblTopPill.ForeColor = BlueAccent;
			}
		}

		private void TriggerBackgroundPoll()
		{
			if (isBusy || isPolling || base.IsDisposed)
			{
				return;
			}
			isPolling = true;
			int stepSnapshot = currentStep;
			string customDirSnap = customOfficialDir;
			string customFileSnap = customArchivePath;
			ThreadPool.QueueUserWorkItem(delegate
			{
				try
				{
					OfficialPackageInfo off = CoreEngine.FindOfficialPackage(customDirSnap);
					ArchiveInfo arc = (off.IsValid ? null : CoreEngine.FindArchive7z(customFileSnap));
					AdbDeviceInfo adb = ((stepSnapshot == 1) ? CoreEngine.QueryAdbDevice(false) : null);
					List<EdlPortInfo> ports = ((stepSnapshot == 2 || stepSnapshot == 3) ? CoreEngine.Detect9008Ports() : null);
					if (!base.IsDisposed)
					{
						BeginInvoke((Action)delegate
						{
							cachedOfficial = off;
							cachedArchive = arc;
							if (adb != null)
							{
								cachedAdb = adb;
							}
							if (ports != null)
							{
								cachedPorts = ports;
							}
							RefreshActiveStepUI();
						});
					}
				}
				catch
				{
				}
				finally
				{
					isPolling = false;
				}
			});
		}

		private void RefreshActiveStepUI()
		{
			if (isBusy)
			{
				return;
			}
			if (cachedOfficial != null && cachedOfficial.IsValid)
			{
				stepCompleted[0] = true;
				StyleBanner(s1Banner, s1BannerTitle, EmeraldBg, EmeraldBorder, Emerald);
				s1BannerTitle.Text = "088 官方包已就绪（共 " + cachedOfficial.ImageFileCount + " 个镜像文件）";
				s1BannerDesc.Text = "路径：" + cachedOfficial.RootPath + "\r\n可直接进入第 2 步检验机型，或直接跳到第 3 步/第 4 步刷机。";
				s1BtnPrimary.Text = "进入第 2 步：检查机型";
				s1BtnPrimary.Tag = "READY";
				s1Progress.Visible = false;
				s1ProgressLabel.Visible = false;
			}
			else if (cachedArchive != null && cachedArchive.IsComplete)
			{
				StyleBanner(s1Banner, s1BannerTitle, BlueBg, BlueBorder, BlueAccent);
				s1BannerTitle.Text = "已检测到完整的 088 官方压缩包（9.58 GB），等待解压";
				s1BannerDesc.Text = "文件：" + cachedArchive.FilePath + "\r\n点击下方绿色按钮即可免密自动解压到 03_088_official。";
				s1BtnPrimary.Text = "一键免密自动解压 (FC(fv:SknR)";
				s1BtnPrimary.Tag = "EXTRACT";
			}
			else if (cachedArchive != null)
			{
				double num = (double)cachedArchive.SizeBytes / 1073741824.0;
				double num2 = Math.Min(99.9, (double)cachedArchive.SizeBytes * 100.0 / 10048999680.0);
				StyleBanner(s1Banner, s1BannerTitle, AmberBg, AmberBorder, AmberAccent);
				s1BannerTitle.Text = (cachedArchive.IsLocked ? "正在通过下载器接收 088 官方包..." : "检测到未下完的 .7z 压缩包");
				s1BannerDesc.Text = string.Format("当前文件：{0}\r\n已下载：{1:F2} GB / 9.36 GB（{2:F1}%）", cachedArchive.FilePath, num, num2);
				s1BtnPrimary.Text = "打开 NDM 继续/重新下载";
				s1BtnPrimary.Tag = "DOWNLOAD";
			}
			else
			{
				StyleBanner(s1Banner, s1BannerTitle, AmberBg, AmberBorder, AmberAccent);
				s1BannerTitle.Text = "尚未检测到 088 官方线刷包";
				s1BannerDesc.Text = "点击下方按钮启动 NeatDM 一键下载 088 官方包（约 9.5GB），下完后会自动识别并提示免密解压。";
				s1BtnPrimary.Text = "用 NDM 一键下载 088 官方包 (9.5GB)";
				s1BtnPrimary.Tag = "DOWNLOAD";
			}
			if (currentStep == 0)
			{
				if (cachedOfficial != null && cachedOfficial.IsValid)
				{
					SetTopPill("088 官方包已就绪", true);
				}
				else
				{
					SetTopPill("等待准备 088 固件", false);
				}
			}
			else if (currentStep == 1 && cachedAdb != null)
			{
				UpdateStep2AdbUI(cachedAdb);
			}
			else if (currentStep == 2)
			{
				UpdatePortCombo(s3CmbPort, s3Banner, s3BannerTitle, s3BannerDesc, cachedPorts, "整包");
			}
			else if (currentStep == 3)
			{
				UpdatePortCombo(s4CmbPort, s4Banner, s4BannerTitle, s4BannerDesc, cachedPorts, "Root");
			}
		}

		private void SetTopPill(string text, bool good)
		{
			lblTopPill.Text = text;
			if (good)
			{
				lblTopPill.BackColor = EmeraldBg;
				lblTopPill.ForeColor = Emerald;
			}
			else
			{
				lblTopPill.BackColor = Color.FromArgb(243, 244, 246);
				lblTopPill.ForeColor = TextSecondary;
			}
		}

		private void UpdateStep2AdbUI(AdbDeviceInfo adb)
		{
			if (adb.State == AdbConnState.Unauthorized)
			{
				StyleBanner(s2Banner, s2BannerTitle, AmberBg, AmberBorder, AmberAccent);
				s2BannerTitle.Text = "检测到未授权设备";
				s2BannerDesc.Text = "请在平板弹出的“允许 USB 调试”对话框中勾选始终允许并点击【允许】。";
				s2ValModel.Text = "等待授权...";
				s2ValSys.Text = "-";
				s2ValBl.Text = "-";
				s2ValSlot.Text = "-";
				SetTopPill("ADB 未授权", false);
				return;
			}
			if (adb.State == AdbConnState.Offline)
			{
				StyleBanner(s2Banner, s2BannerTitle, AmberBg, AmberBorder, AmberAccent);
				s2BannerTitle.Text = "设备状态为 offline";
				s2BannerDesc.Text = "请重新插拔 USB 数据线，或在开发者选项中重新开关一次 USB 调试。";
				SetTopPill("ADB 离线", false);
				return;
			}
			if (adb.State == AdbConnState.Multiple)
			{
				StyleBanner(s2Banner, s2BannerTitle, RedBg, RedBorder, RedAccent);
				s2BannerTitle.Text = "检测到多台 ADB 设备（" + adb.DeviceCount + " 台）";
				s2BannerDesc.Text = "为防刷错设备，请拔掉其他手机/平板并关闭电脑模拟器后重试。";
				SetTopPill("多台设备冲突", false);
				return;
			}
			if (adb.State == AdbConnState.None)
			{
				StyleBanner(s2Banner, s2BannerTitle, BlueBg, BlueBorder, BlueAccent);
				s2BannerTitle.Text = "尚未检测到 ADB 设备";
				s2BannerDesc.Text = "请开机进入系统并打开开发者选项中的 USB 调试，再用数据线连接电脑（若已在 9008 模式且确认是 TB323FU，可直接点下一步）。";
				s2ValModel.Text = "未连接";
				s2ValSys.Text = "-";
				s2ValBl.Text = "-";
				s2ValSlot.Text = "-";
				SetTopPill("等待连接平板", false);
				return;
			}
			s2ValModel.Text = (string.IsNullOrEmpty(adb.Model) ? "(空)" : adb.Model);
			s2ValSys.Text = (string.IsNullOrEmpty(adb.SystemVersion) ? "(未读到)" : adb.SystemVersion);
			s2ValBl.Text = ((adb.BootloaderLocked == "1") ? "1 (已锁定，免解BL正常)" : adb.BootloaderLocked);
			s2ValSlot.Text = (string.IsNullOrEmpty(adb.SlotSuffix) ? "(未知)" : adb.SlotSuffix);
			if (string.Equals(adb.Model, "TB323FU", StringComparison.OrdinalIgnoreCase))
			{
				stepCompleted[1] = true;
				if (string.Equals(adb.SlotSuffix, "_b", StringComparison.OrdinalIgnoreCase))
				{
					StyleBanner(s2Banner, s2BannerTitle, AmberBg, AmberBorder, AmberAccent);
					s2BannerTitle.Text = "机型校验通过：TB323FU（注意：当前在 _b 槽）";
					s2BannerDesc.Text = "检测到当前处于 _b 槽！请务必按顺序先走第 3 步刷 088 整包切回 _a 槽，不可跳过整包直接刷 root。";
				}
				else
				{
					StyleBanner(s2Banner, s2BannerTitle, EmeraldBg, EmeraldBorder, Emerald);
					s2BannerTitle.Text = "机型校验通过：联想拯救者 Y700 五代 (TB323FU)";
					s2BannerDesc.Text = "设备校验完全匹配，可以安全点击右下角【下一步】进入刷机流程。";
				}
				SetTopPill("ADB 已就绪: TB323FU", true);
			}
			else
			{
				StyleBanner(s2Banner, s2BannerTitle, RedBg, RedBorder, RedAccent);
				s2BannerTitle.Text = "机型不匹配，已拦截！";
				s2BannerDesc.Text = "实际读到型号：" + adb.Model + "。本工具仅限 TB323FU，刷其他机型会变砖，请立即停止！";
				SetTopPill("非 TB323FU 已拦截", false);
			}
		}

		private void UpdatePortCombo(ComboBox cmb, Panel banner, Label title, Label desc, List<EdlPortInfo> ports, string modeName)
		{
			string text = ((cmb.SelectedItem is EdlPortInfo) ? ((EdlPortInfo)cmb.SelectedItem).PortName : null);
			cmb.Items.Clear();
			if (ports != null)
			{
				foreach (EdlPortInfo port in ports)
				{
					cmb.Items.Add(port);
				}
			}
			if (cmb.Items.Count > 0)
			{
				int selectedIndex = 0;
				if (!string.IsNullOrEmpty(text))
				{
					for (int i = 0; i < cmb.Items.Count; i++)
					{
						if (((EdlPortInfo)cmb.Items[i]).PortName == text)
						{
							selectedIndex = i;
							break;
						}
					}
				}
				cmb.SelectedIndex = selectedIndex;
				EdlPortInfo edlPortInfo = (EdlPortInfo)cmb.SelectedItem;
				StyleBanner(banner, title, EmeraldBg, EmeraldBorder, Emerald);
				title.Text = "已自动探测到 9008 设备：" + edlPortInfo.PortName;
				desc.Text = edlPortInfo.DeviceName + " —— 端口就绪，可直接点击右侧绿色按钮开始刷写" + modeName + "。";
				SetTopPill("9008 就绪: " + edlPortInfo.PortName, true);
			}
			else
			{
				StyleBanner(banner, title, AmberBg, AmberBorder, AmberAccent);
				title.Text = "暂未检测到 9008 设备";
				desc.Text = "请把平板完全关机，按住【音量+】不松开再插 USB 线，等待上方自动识别出 Qualcomm 9008 (COMx)。";
				SetTopPill("等待进入 9008 模式", false);
			}
		}

		private void OnStep1PrimaryClick(object sender, EventArgs e)
		{
			string text = s1BtnPrimary.Tag as string;
			if (text == "READY")
			{
				SetStep(1);
				return;
			}
			if (text == "EXTRACT" && cachedArchive != null)
			{
				StartArchiveExtraction(cachedArchive.FilePath);
				return;
			}
			try
			{
				Clipboard.SetText("https://zsk-cdn.lenovows.com/%E7%9F%A5%E8%AF%86%E5%BA%93/Flash_tool_image/TB323_ZUXOS_2.0.12.088_Tool.7z");
			}
			catch
			{
			}
			if (CoreEngine.LaunchNdmDownload(AppendLog))
			{
				MessageBox.Show("已自动启动 Neat Download Manager (NDM) 下载 088 官方包！\n\n• 下载直链已同时复制到剪贴板（若 NDM 未自动弹出新建任务窗口，可直接在 NDM 点新建任务粘贴）。\n• 建议保存位置：工具包的 03_088_official 文件夹，或系统默认“下载”文件夹。\n• 下载完成后本界面会自动识别，届时点击【一键免密自动解压】即可。", "已唤起 NDM 下载器", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			}
			else
			{
				MessageBox.Show("未能启动 NeatDM.exe，已将官方包直链复制到剪贴板，请用浏览器或下载工具下载后放到 03_088_official：\n\nhttps://zsk-cdn.lenovows.com/%E7%9F%A5%E8%AF%86%E5%BA%93/Flash_tool_image/TB323_ZUXOS_2.0.12.088_Tool.7z", "提示", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
			}
		}

		private void OnBrowseArchiveClick(object sender, EventArgs e)
		{
			using (OpenFileDialog openFileDialog = new OpenFileDialog())
			{
				openFileDialog.Title = "选择已下载的 TB323_ZUXOS_2.0.12.088_Tool.7z";
				openFileDialog.Filter = "7z 压缩包 (*.7z)|*.7z|所有文件 (*.*)|*.*";
				if (openFileDialog.ShowDialog(this) == DialogResult.OK)
				{
					customArchivePath = openFileDialog.FileName;
					AppendLog("[选择压缩包] " + customArchivePath);
					TriggerBackgroundPoll();
				}
			}
		}

		private void OnBrowseOfficialDirClick(object sender, EventArgs e)
		{
			using (FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog())
			{
				folderBrowserDialog.Description = "请选择已解压的 TB323_ZUXOS_2.0.12.088_Tool 文件夹";
				if (folderBrowserDialog.ShowDialog(this) == DialogResult.OK)
				{
					OfficialPackageInfo officialPackageInfo = CoreEngine.FindOfficialPackage(folderBrowserDialog.SelectedPath);
					if (officialPackageInfo.IsValid)
					{
						customOfficialDir = officialPackageInfo.RootPath;
						AppendLog("[选择官方包] " + customOfficialDir);
						TriggerBackgroundPoll();
					}
					else
					{
						MessageBox.Show("所选目录中未找到完整的 image\\multi_image_qti.mbn 与 tool\\QSaharaServer.exe，请检查解压层级。", "目录无效", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
					}
				}
			}
		}

		private void StartArchiveExtraction(string archivePath)
		{
			SetBusy(true, "正在自动解压 088 官方包...");
			s1Progress.Value = 0;
			s1Progress.Visible = true;
			s1ProgressLabel.Text = "正在调用 7zr 免密解压（约 16.3 GB，请耐心等待 2-5 分钟）...";
			s1ProgressLabel.Visible = true;
			ThreadPool.QueueUserWorkItem(delegate
			{
				bool ok = CoreEngine.ExtractArchiveSync(archivePath, delegate(int pct)
				{
					if (!base.IsDisposed)
					{
						BeginInvoke((Action)delegate
						{
							s1Progress.Value = Math.Max(0, Math.Min(100, pct));
							s1ProgressLabel.Text = "正在免密自动解压官方 088 固件包... " + pct + "%";
						});
					}
				}, AppendLog);
				if (!base.IsDisposed)
				{
					BeginInvoke((Action)delegate
					{
						SetBusy(false, null);
						if (ok)
						{
							stepCompleted[0] = true;
							TriggerBackgroundPoll();
							MessageBox.Show("088 官方固件包已免密解压并校验完成！\n点击确定后将自动进入第 2 步。", "解压成功", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
							SetStep(1);
						}
						else
						{
							s1ProgressLabel.Text = "解压失败，请展开左下角详细日志查看原因。";
							MessageBox.Show("解压失败，请检查磁盘剩余空间（需 20GB 以上）或压缩包是否完整。", "解压失败", MessageBoxButtons.OK, MessageBoxIcon.Hand);
						}
					});
				}
			});
		}

		private void OnFlash088Click(object sender, EventArgs e)
		{
			if (cachedOfficial == null || !cachedOfficial.IsValid)
			{
				MessageBox.Show("尚未准备好 088 官方固件包，请先回到第 1 步完成下载与解压。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
				return;
			}
			EdlPortInfo edlPortInfo = s3CmbPort.SelectedItem as EdlPortInfo;
			if (edlPortInfo == null)
			{
				MessageBox.Show("未检测到 9008 端口！请将平板完全关机，按住【音量+】插线后再试。", "未就绪", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
			}
			else
			{
				if (MessageBox.Show("确认使用端口 " + edlPortInfo.PortName + " 刷写官方 088 整包？\n\n• 刷写将彻底清空平板全部数据（耗时约 5-8 分钟）。\n• 刷写过程中切勿拔线或断电！", "确认刷写 088 整包", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
				{
					return;
				}
				SetBusy(true, "正在刷写 088 整包...");
				s3Progress.Value = 0;
				s3ProgressLabel.Text = "正在通过 " + edlPortInfo.PortName + " 引导 Sahara 并写入官方分区...";
				OfficialPackageInfo offSnap = cachedOfficial;
				string portName = edlPortInfo.PortName;
				ThreadPool.QueueUserWorkItem(delegate
				{
					bool ok = CoreEngine.Flash088Full(offSnap, portName, delegate(int pct)
					{
						if (!base.IsDisposed)
						{
							BeginInvoke((Action)delegate
							{
								s3Progress.Value = Math.Max(0, Math.Min(100, pct));
								s3ProgressLabel.Text = "正在刷写 088 官方整包... " + pct + "%（切勿拔线）";
							});
						}
					}, AppendLog);
					if (!base.IsDisposed)
					{
						BeginInvoke((Action)delegate
						{
							SetBusy(false, null);
							if (ok)
							{
								stepCompleted[2] = true;
								s3Progress.Value = 100;
								s3ProgressLabel.Text = "All Finished Successfully! 平板正在自动重启，首次开机约 1-3 分钟。";
								MessageBox.Show("088 官方整包刷写成功！\n\n接下来请按卡片内【首启必看】操作：\n1) 若停在 Recovery 提示 fs_mgr_mount_all，选 Factory data reset 格式化一次即可。\n2) 进桌面跳过 WiFi/账号，确认版本 2.0.12.088。\n3) 再关机按住【音量+】插线进 9008，进入第 4 步刷入 Root。", "088 整包刷写完成", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
							}
							else
							{
								s3ProgressLabel.Text = "刷写失败！请勿拔线，可展开详细日志排查，或长按电源+音量- 15秒强关后重进 9008 重试。";
								MessageBox.Show("088 整包刷写失败，请展开详细日志查看具体报错。", "刷写失败", MessageBoxButtons.OK, MessageBoxIcon.Hand);
							}
							TriggerBackgroundPoll();
						});
					}
				});
			}
		}

		private void OnFlashRootClick(object sender, EventArgs e)
		{
			if (cachedOfficial == null || !cachedOfficial.IsValid)
			{
				MessageBox.Show("需要官方 088 包中的 QSaharaServer 与 fh_loader，请先在第 1 步定位官方包。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
				return;
			}
			if (!Config.HasRequiredRootFiles())
			{
				MessageBox.Show("02_root_files 目录缺少 y7005ksu.img / efisp / rawprogram4.xml。", "文件缺失", MessageBoxButtons.OK, MessageBoxIcon.Hand);
				return;
			}
			EdlPortInfo edlPortInfo = s4CmbPort.SelectedItem as EdlPortInfo;
			if (edlPortInfo == null)
			{
				MessageBox.Show("未检测到 9008 端口！请先确认能进入 088 系统，再关机按住【音量+】插线进 9008。", "未就绪", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
				return;
			}
			SetBusy(true, "正在刷入 Root + 免黄字...");
			s4Progress.Value = 0;
			s4ProgressLabel.Text = "正在通过 " + edlPortInfo.PortName + " 写入 init_boot_a + efisp...";
			OfficialPackageInfo offSnap = cachedOfficial;
			string portName = edlPortInfo.PortName;
			ThreadPool.QueueUserWorkItem(delegate
			{
				bool ok = CoreEngine.FlashRootOnly(offSnap, portName, delegate(int pct)
				{
					if (!base.IsDisposed)
					{
						BeginInvoke((Action)delegate
						{
							s4Progress.Value = Math.Max(0, Math.Min(100, pct));
							s4ProgressLabel.Text = "正在写入 Root 与免黄字 EFI... " + pct + "%";
						});
					}
				}, AppendLog);
				if (!base.IsDisposed)
				{
					BeginInvoke((Action)delegate
					{
						SetBusy(false, null);
						if (ok)
						{
							stepCompleted[3] = true;
							s4Progress.Value = 100;
							s4ProgressLabel.Text = "All Finished Successfully! Root 与免黄字已写入，平板正在重启。";
							MessageBox.Show("Root 与免黄字 EFI 写入成功！\n\n请等平板开机（确认底部没有黄色小字），打开 USB 调试后点击右下角【下一步】完成最终验证与安装 KSU 管理器。", "Root 写入成功", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
						}
						else
						{
							s4ProgressLabel.Text = "Root 写入失败！若开机异常，请回到第 3 步进 9008 重刷官方 088 恢复。";
							MessageBox.Show("Root 写入失败，请展开详细日志排查。", "写入失败", MessageBoxButtons.OK, MessageBoxIcon.Hand);
						}
						TriggerBackgroundPoll();
					});
				}
			});
		}

		private void OnVerifyClick(object sender, EventArgs e)
		{
			SetBusy(true, "正在验证设备 Root 状态...");
			ThreadPool.QueueUserWorkItem(delegate
			{
				AdbDeviceInfo adb = CoreEngine.QueryAdbDevice(true);
				if (!base.IsDisposed)
				{
					BeginInvoke((Action)delegate
					{
						SetBusy(false, null);
						if (adb.State != AdbConnState.Ready)
						{
							StyleBanner(s5Banner, s5BannerTitle, AmberBg, AmberBorder, AmberAccent);
							s5BannerTitle.Text = ((adb.State == AdbConnState.Unauthorized) ? "请在平板点击【允许 USB 调试】" : "未检测到已授权的 ADB 设备");
							s5BannerDesc.Text = "请等待平板开机进入桌面并开启 USB 调试后重试。";
							SetTopPill("等待平板开机授权", false);
						}
						else
						{
							s5ValSys.Text = adb.SystemVersion + ((adb.SystemVersion == "ZUXOS_2.0.12.088_260610_PRC") ? "  (匹配)" : "");
							s5ValKernel.Text = adb.KernelRelease + ((adb.KernelRelease == "6.12.30-android16-5-g1750f757fabe-ab13938768-4k") ? "  (匹配)" : "");
							s5ValBl.Text = "flash.locked=" + adb.BootloaderLocked + " / verifiedboot=" + adb.VerifiedBootState;
							s5ValKsu.Text = (adb.HasKernelSuModule ? ("已加载 (" + adb.KernelSuModuleLine + ")") : "未在 /proc/modules 中检测到 kernelsu");
							if (adb.HasKernelSuModule)
							{
								stepCompleted[4] = true;
								StyleBanner(s5Banner, s5BannerTitle, EmeraldBg, EmeraldBorder, Emerald);
								s5BannerTitle.Text = "恭喜！088 + KernelSU Root + 免黄字 验证全部通过！";
								s5BannerDesc.Text = "现在可点击右侧【一键安装 KSU管理器.apk】，然后切记关闭系统自动更新。";
								SetTopPill("验证通过 · Root 已生效", true);
							}
							else
							{
								StyleBanner(s5Banner, s5BannerTitle, AmberBg, AmberBorder, AmberAccent);
								s5BannerTitle.Text = "已连接设备，但暂未检测到 kernelsu 模块";
								s5BannerDesc.Text = "请确认已完成第 4 步（且当前槽位为 _a），必要时可重新进 9008 刷一次第 4 步。";
								SetTopPill("未检测到 kernelsu", false);
							}
							AppendLog("[验证] model=" + adb.Model + ", sys=" + adb.SystemVersion + ", ksu=" + adb.HasKernelSuModule + ", su=" + adb.SuIdOutput);
						}
					});
				}
			});
		}

		private void OnInstallKsuClick(object sender, EventArgs e)
		{
			SetBusy(true, "正在安装 KSU 管理器...");
			ThreadPool.QueueUserWorkItem(delegate
			{
				bool ok = CoreEngine.InstallKsuApk(AppendLog);
				if (!base.IsDisposed)
				{
					BeginInvoke((Action)delegate
					{
						SetBusy(false, null);
						SetTopPill(ok ? "KSU 管理器已安装" : "安装失败", ok);
						MessageBox.Show(ok ? "KSU管理器.apk 安装成功！请在平板上打开它，应显示「工作中 / LKM」。\n\n最后提醒：请立刻关闭系统自动更新！" : "安装失败，请确认平板已连接并授权 USB 调试，或查看详细日志。", ok ? "安装成功" : "安装失败", MessageBoxButtons.OK, ok ? MessageBoxIcon.Asterisk : MessageBoxIcon.Exclamation);
					});
				}
			});
		}

		private static void CheckContainerLayout(Control container, string scope, List<string> issues)
		{
			List<Control> list = new List<Control>();
			foreach (Control control in container.Controls)
			{
				if (!control.Visible)
				{
					continue;
				}
				if (control.Right > container.ClientSize.Width + 1 || control.Bottom > container.ClientSize.Height + 1 || control.Left < 0 || control.Top < 0)
				{
					issues.Add(string.Format("{0}: [{1}] bounds {2} exceed client {3}", scope, control.Text, control.Bounds, container.ClientSize));
				}
				if (control is Button && !string.IsNullOrEmpty(control.Text))
				{
					Size size = TextRenderer.MeasureText(control.Text, control.Font);
					if (size.Width > control.ClientSize.Width - 6)
					{
						issues.Add(string.Format("{0}: Button [{1}] text width {2} > btn width {3}", scope, control.Text, size.Width, control.ClientSize.Width));
					}
				}
				list.Add(control);
				if (control is Panel && control.Controls.Count > 0)
				{
					CheckContainerLayout(control, scope + "/" + control.Name, issues);
				}
			}
			for (int i = 0; i < list.Count; i++)
			{
				for (int j = i + 1; j < list.Count; j++)
				{
					Rectangle bounds = list[i].Bounds;
					Rectangle bounds2 = list[j].Bounds;
					if (bounds.IntersectsWith(bounds2))
					{
						issues.Add(string.Format("{0}: overlap [{1}] {2} vs [{3}] {4}", scope, list[i].Text, bounds, list[j].Text, bounds2));
					}
				}
			}
		}

		public string RunSelfTestDiagnostics()
		{
			OfficialPackageInfo officialPackageInfo = CoreEngine.FindOfficialPackage(null);
			ArchiveInfo archiveInfo = CoreEngine.FindArchive7z(null);
			List<EdlPortInfo> list = CoreEngine.Detect9008Ports();
			PerformLayout();
			List<string> list2 = new List<string>();
			CheckContainerLayout(this, "MainForm", list2);
			for (int i = 0; i < 5; i++)
			{
				SetStep(i);
				stepPages[i].PerformLayout();
				CheckContainerLayout(stepPages[i], "Step" + (i + 1), list2);
			}
			SetStep(0);
			using (HelpDialog helpDialog = new HelpDialog(1))
			{
				helpDialog.PerformLayout();
				if (helpDialog.Text.Length == 0)
				{
					throw new InvalidOperationException("HelpDialog empty title");
				}
				CheckContainerLayout(helpDialog, "HelpDialog", list2);
			}
			if (list2.Count > 0)
			{
				throw new InvalidOperationException("Layout check failed: " + string.Join(" | ", list2.ToArray()));
			}
			return string.Format("SelfTest OK | dpiScale={0:F2} | ClientSize={1} | LayoutIssues=0 | OfficialValid={2} | ArchiveFound={3} | Ports={4}", dpiScale, base.ClientSize, officialPackageInfo.IsValid, (archiveInfo != null) ? archiveInfo.FilePath : "none", list.Count);
		}
	}
}
