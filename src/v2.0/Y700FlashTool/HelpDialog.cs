using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Y700FlashTool
{
	internal sealed class HelpDialog : Form
	{
		private readonly float dpiScale = 1f;

		private readonly Color BgCanvas = Color.FromArgb(245, 247, 250);

		private readonly Color BgCard = Color.White;

		private readonly Color BorderGray = Color.FromArgb(229, 231, 235);

		private readonly Color TextPrimary = Color.FromArgb(17, 24, 39);

		private readonly Color TextSecondary = Color.FromArgb(75, 85, 99);

		private readonly Color Emerald = Color.FromArgb(5, 150, 105);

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

		public HelpDialog(int initialTabIndex)
		{
			base.AutoScaleMode = AutoScaleMode.None;
			using (Graphics graphics = CreateGraphics())
			{
				dpiScale = Math.Max(1f, graphics.DpiX / 96f);
			}
			Text = "使用教程 / 救砖助手 / 关于";
			base.ClientSize = Sz(800, 560);
			MinimumSize = Sz(760, 500);
			base.StartPosition = FormStartPosition.CenterParent;
			BackColor = BgCanvas;
			Font = new Font("Microsoft YaHei UI", 9.5f);
			base.FormBorderStyle = FormBorderStyle.FixedDialog;
			base.MaximizeBox = false;
			base.MinimizeBox = false;
			Panel panel = new Panel
			{
				Dock = DockStyle.Top,
				Height = S(60),
				BackColor = BgCard,
				Padding = Pad(20, 12, 20, 8)
			};
			Label value = new Label
			{
				Text = "Y700 五代（TB323FU）使用教程与救砖助手",
				Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold),
				ForeColor = TextPrimary,
				AutoSize = true,
				Location = Pt(20, 16)
			};
			panel.Controls.Add(value);
			Panel value2 = new Panel
			{
				Dock = DockStyle.Top,
				Height = 1,
				BackColor = BorderGray
			};
			TabControl tabControl = new TabControl
			{
				Dock = DockStyle.Fill,
				Padding = Pt(14, 6)
			};
			TabPage tabPage = new TabPage("  1. 完整极简教程  ")
			{
				BackColor = BgCanvas,
				Padding = Pad(12, 12, 12, 12)
			};
			TabPage tabPage2 = new TabPage("  2. 救砖与故障处理  ")
			{
				BackColor = BgCanvas,
				Padding = Pad(12, 12, 12, 12)
			};
			TabPage tabPage3 = new TabPage("  3. 关于与免责  ")
			{
				BackColor = BgCanvas,
				Padding = Pad(12, 12, 12, 12)
			};
			tabPage.Controls.Add(CreateReadOnlyBox(GetGuideText()));
			tabPage2.Controls.Add(CreateReadOnlyBox(GetRescueText()));
			tabPage3.Controls.Add(CreateReadOnlyBox(GetAboutText()));
			tabControl.TabPages.Add(tabPage);
			tabControl.TabPages.Add(tabPage2);
			tabControl.TabPages.Add(tabPage3);
			if (initialTabIndex >= 0 && initialTabIndex < tabControl.TabPages.Count)
			{
				tabControl.SelectedIndex = initialTabIndex;
			}
			Panel panel2 = new Panel
			{
				Dock = DockStyle.Fill,
				Padding = Pad(14, 10, 14, 8),
				BackColor = BgCanvas
			};
			panel2.Controls.Add(tabControl);
			Panel panel3 = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = S(60),
				BackColor = BgCard
			};
			Panel value3 = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = 1,
				BackColor = BorderGray
			};
			Button button = CreateActionBtn("打开紫罗兰工具箱 (装驱动)", false);
			button.Location = Pt(16, 12);
			button.Size = Sz(216, 36);
			button.Click += delegate
			{
				if (File.Exists(Config.VioletToolPath))
				{
					try
					{
						Process.Start(new ProcessStartInfo(Config.VioletToolPath)
						{
							UseShellExecute = true
						});
						return;
					}
					catch (Exception ex2)
					{
						MessageBox.Show("启动失败：" + ex2.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
						return;
					}
				}
				MessageBox.Show("未找到：" + Config.VioletToolPath, "提示", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			};
			Button button2 = CreateActionBtn("打开 03_088_official", false);
			button2.Location = Pt(244, 12);
			button2.Size = Sz(176, 36);
			button2.Click += delegate
			{
				try
				{
					Directory.CreateDirectory(Config.OfficialDir);
					Process.Start("explorer.exe", "\"" + Config.OfficialDir + "\"");
				}
				catch (Exception ex)
				{
					MessageBox.Show("打开失败：" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
				}
			};
			Button button3 = CreateActionBtn("复制 088 解压密码", false);
			button3.Location = Pt(432, 12);
			button3.Size = Sz(166, 36);
			button3.Click += delegate
			{
				try
				{
					Clipboard.SetText("FC(fv:SknR");
					MessageBox.Show("已复制解压密码到剪贴板：\nFC(fv:SknR", "已复制", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
				}
				catch
				{
				}
			};
			Button button4 = CreateActionBtn("关闭", true);
			button4.Size = Sz(96, 36);
			button4.Location = new Point(panel3.ClientSize.Width - button4.Width - S(16), S(12));
			button4.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			button4.Click += delegate
			{
				Close();
			};
			panel3.Controls.Add(button);
			panel3.Controls.Add(button2);
			panel3.Controls.Add(button3);
			panel3.Controls.Add(button4);
			base.Controls.Add(panel2);
			base.Controls.Add(value3);
			base.Controls.Add(panel3);
			base.Controls.Add(value2);
			base.Controls.Add(panel);
		}

		private TextBox CreateReadOnlyBox(string content)
		{
			TextBox textBox = new TextBox();
			textBox.Dock = DockStyle.Fill;
			textBox.Multiline = true;
			textBox.ReadOnly = true;
			textBox.ScrollBars = ScrollBars.Vertical;
			textBox.BackColor = BgCard;
			textBox.ForeColor = TextPrimary;
			textBox.BorderStyle = BorderStyle.FixedSingle;
			textBox.Font = new Font("Microsoft YaHei UI", 9.5f);
			textBox.Text = content;
			return textBox;
		}

		private Button CreateActionBtn(string text, bool primary)
		{
			Button button = new Button();
			button.Text = text;
			button.FlatStyle = FlatStyle.Flat;
			button.Cursor = Cursors.Hand;
			button.Font = new Font("Microsoft YaHei UI", 9f, primary ? FontStyle.Bold : FontStyle.Regular);
			Button button2 = button;
			if (primary)
			{
				button2.BackColor = Emerald;
				button2.ForeColor = Color.White;
				button2.FlatAppearance.BorderSize = 0;
			}
			else
			{
				button2.BackColor = Color.FromArgb(249, 250, 251);
				button2.ForeColor = TextSecondary;
				button2.FlatAppearance.BorderSize = 1;
				button2.FlatAppearance.BorderColor = BorderGray;
			}
			return button2;
		}

		private static string GetGuideText()
		{
			return "【核心 5 步极简流程】\r\n  ① 准备固件：若尚未下载 088 官方包，点击 NDM 一键下载（9.5GB 断点续传），下完点一键免密自动解压。\r\n     官方包解压密码：FC(fv:SknR（v2.0 已内置，无需手动输入）。\r\n\r\n  ② 检查机型：平板开机开 USB 调试并插线，点平板上的【允许】，确认型号为 TB323FU。\r\n\r\n  ③ 刷 088 整包：平板完全关机 → 按住【音量+】不松开 → 插长边 USB 口进 9008 → 点击开始刷写（约 5-8 分钟）。\r\n     ※ 刷完开机请跳过 WiFi / 账号 / 密码！确认版本为 2.0.12.088。\r\n\r\n  ④ 刷入 Root：再次关机 → 按住【音量+】插线进 9008 → 一键写入 init_boot_a + efisp（约 1 分钟）。\r\n\r\n  ⑤ 验证与收尾：开机观察屏幕底部已无黄色小字，开 USB 调试点重新验证，并一键安装 KSU管理器.apk。\r\n\r\n【刷机前必须确认】\r\n  1. 仅限联想拯救者 Y700 五代（TB323FU），四代/三代等其他机型绝对不可刷！\r\n  2. 平板电量 >= 50%；刷 088 会清空全部用户数据，提前备份重要文件。\r\n  3. 刷机前在系统里退出联想账号/谷歌账号、取消锁屏密码，防止重置后触发激活锁。\r\n\r\n【Root 成功后必须遵守的规矩】\r\n  1. 立刻关闭系统自动更新（设置 - 系统更新），OTA 会覆盖 init_boot 导致丢 root！\r\n  2. 不要再次刷官方整包，也不要在系统内恢复出厂设置（会清空 /data/adb）。\r\n  3. 装 Magisk/KSU 模块前确认支持 Android 16 / arm64。";
		}

		private static string GetRescueText()
		{
			return "【常见故障与一键救砖指引】\r\n\r\n1. 刷完 088 首启停在 Recovery 并报错：\r\n   Can't load Android system. Your data may be corrupt. Reason: fs_mgr_mount_all\r\n   → 原因：userdata 与 metadata 分区加密密钥不匹配，与 root 无关，不需要重刷。\r\n   → 处理：在 Recovery 用音量键选择 Factory data reset，按电源键确认格式化一次，重启即可正常进系统。\r\n\r\n2. 首启进入普通 Recovery 菜单（无上述报错）\r\n   → 用音量键选择 Reboot system now，电源键确认重启即可。\r\n\r\n3. 刷完 root 后开不了机 / 反复重启 / 卡开机画面\r\n   → 长按电源+音量- 15 秒强制关机，按住【音量+】插线进 9008，回到第 ③ 步重刷 088 官方整包即可完整恢复。\r\n\r\n4. 刷完 root 开机底部仍然有黄色小字\r\n   → 说明 efisp 未写入成功，再次进入 9008 重跑一次第 ④ 步（刷入 Root）即可。\r\n\r\n5. 电脑不识别 9008（设备管理器看不到 Qualcomm HS-USB QDLoader 9008）\r\n   → 换原装数据线、插平板长边 USB 口、插电脑主板后置 USB 口；\r\n   → 点击下方【打开紫罗兰工具箱】安装高通 9008 驱动后重试。\r\n\r\n6. 验证提示 su: not found\r\n   → 这是 KSU 还未给 Shell 授权，不算失败；装好 KSU管理器 后在「超级用户」中按需授权即可。";
		}

		private static string GetAboutText()
		{
			return "Y700 五代免解BL 一键刷机工具  v2.0\r\n\r\n作者：闲鱼：菠萝味的鱼\r\n标语：独家开发 · 最简单的一键自动化工具\r\n版权：Copyright (C) 2026 菠萝味的鱼  All Rights Reserved\r\n\r\n适用基线：\r\n  机型 / 型号：联想拯救者 Y700 五代（TB323FU）\r\n  系统版本：ZUXOS_2.0.12.088_260610_PRC\r\n  内核版本：6.12.30-android16-5-g1750f757fabe-ab13938768-4k\r\n  方案特性：全程不解锁 Bootloader（flash.locked=1），EDL 刷官方 088 + LKM KernelSU + efisp 免黄字。\r\n\r\n免责声明：\r\n  本工具仅供个人学习研究使用，禁止商用、倒卖或去除版权信息。\r\n  本程序按\"现状\"提供，不附带任何担保；线刷有风险，因使用本程序造成的数据丢失、设备损坏或其他任何后果，由使用者自行承担。\r\n  备用命令行工具：同目录 01_Y700五代免解BL刷机工具_v1.2.bat 仍可作为备用入口。";
		}
	}
}
