using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace Y700FlashTool
{
	internal static class Program
	{
		[DllImport("user32.dll")]
		private static extern bool SetProcessDPIAware();

		private static bool IsAdmin()
		{
			try
			{
				using (WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent())
				{
					return new WindowsPrincipal(ntIdentity).IsInRole(WindowsBuiltInRole.Administrator);
				}
			}
			catch
			{
				return false;
			}
		}

		private static bool Elevate()
		{
			try
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location);
				processStartInfo.UseShellExecute = true;
				processStartInfo.Verb = "runas";
				Process.Start(processStartInfo);
				return true;
			}
			catch
			{
				return false;
			}
		}

		[STAThread]
		private static int Main(string[] args)
		{
			try
			{
				SetProcessDPIAware();
			}
			catch
			{
			}
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			if (args != null && args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
			{
				try
				{
					using (MainForm mainForm = new MainForm())
					{
						string text = mainForm.RunSelfTestDiagnostics();
						if (args.Length > 1)
						{
							File.WriteAllText(args[1], text + Environment.NewLine, Encoding.UTF8);
						}
					}
					return 0;
				}
				catch (Exception ex)
				{
					if (args.Length > 1)
					{
						File.WriteAllText(args[1], string.Concat("SelfTest FAILED: ", ex, Environment.NewLine), Encoding.UTF8);
					}
					return 2;
				}
			}
			if (!IsAdmin())
			{
				if (!Elevate())
				{
					MessageBox.Show("刷机与 9008 端口通信需要管理员权限。\n请右键本程序并选择【以管理员身份运行】后重试。", "Y700 五代免解BL 一键刷机工具", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
					return 1;
				}
				return 0;
			}
			if (!Config.HasRequiredRootFiles() || !File.Exists(Config.AdbPath))
			{
				MessageBox.Show("工具包不完整，缺少 02_root_files 或 04_tools\\adb\\adb.exe！\n请把整个 Y700五代免解BL_ROOT工具包 文件夹完整解压后再运行。", "Y700 五代免解BL 一键刷机工具", MessageBoxButtons.OK, MessageBoxIcon.Hand);
				return 1;
			}
			Application.Run(new MainForm());
			return 0;
		}
	}
}
