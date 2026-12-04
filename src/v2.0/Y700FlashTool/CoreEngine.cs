using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Y700FlashTool
{
	internal static class CoreEngine
	{
		public static OfficialPackageInfo FindOfficialPackage(string customDir)
		{
			List<string> list = new List<string>();
			if (!string.IsNullOrEmpty(customDir))
			{
				string text = customDir.Trim().Trim('"').TrimEnd('\\', '/');
				list.Add(text);
				list.Add(Path.Combine(text, "TB323_ZUXOS_2.0.12.088_Tool"));
				list.Add(Path.Combine(text, "TB323_ZUXOS_2.0.12.088_Tool\\TB323_ZUXOS_2.0.12.088_Tool"));
			}
			string officialDir = Config.OfficialDir;
			if (Directory.Exists(officialDir))
			{
				list.Add(officialDir);
				list.Add(Path.Combine(officialDir, "TB323_ZUXOS_2.0.12.088_Tool"));
				list.Add(Path.Combine(officialDir, "TB323_ZUXOS_2.0.12.088_Tool\\TB323_ZUXOS_2.0.12.088_Tool"));
				try
				{
					string[] files = Directory.GetFiles(officialDir, "QSaharaServer.exe", SearchOption.AllDirectories);
					string[] array = files;
					foreach (string path in array)
					{
						DirectoryInfo parent = Directory.GetParent(Path.GetDirectoryName(path));
						if (parent != null)
						{
							list.Add(parent.FullName);
						}
					}
				}
				catch
				{
				}
			}
			try
			{
				DirectoryInfo parent2 = Directory.GetParent(Config.KitDir);
				if (parent2 != null && parent2.Exists)
				{
					list.Add(Path.Combine(parent2.FullName, "TB323_ZUXOS_2.0.12.088_Tool"));
					list.Add(Path.Combine(parent2.FullName, "TB323_ZUXOS_2.0.12.088_Tool\\TB323_ZUXOS_2.0.12.088_Tool"));
					string[] directories = Directory.GetDirectories(parent2.FullName, "*088*");
					foreach (string text2 in directories)
					{
						list.Add(text2);
						list.Add(Path.Combine(text2, "TB323_ZUXOS_2.0.12.088_Tool"));
					}
				}
			}
			catch
			{
			}
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string item in list)
			{
				if (string.IsNullOrEmpty(item))
				{
					continue;
				}
				string fullPath;
				try
				{
					fullPath = Path.GetFullPath(item);
				}
				catch
				{
					continue;
				}
				if (hashSet.Add(fullPath))
				{
					OfficialPackageInfo officialPackageInfo = ValidateOfficialDir(fullPath);
					if (officialPackageInfo.IsValid)
					{
						return officialPackageInfo;
					}
				}
			}
			OfficialPackageInfo officialPackageInfo2 = new OfficialPackageInfo();
			officialPackageInfo2.IsValid = false;
			return officialPackageInfo2;
		}

		private static OfficialPackageInfo ValidateOfficialDir(string dir)
		{
			OfficialPackageInfo officialPackageInfo = new OfficialPackageInfo();
			officialPackageInfo.RootPath = dir;
			officialPackageInfo.IsValid = false;
			OfficialPackageInfo officialPackageInfo2 = officialPackageInfo;
			if (!Directory.Exists(dir))
			{
				return officialPackageInfo2;
			}
			string text = Path.Combine(dir, "image");
			string text2 = Path.Combine(dir, "tool\\QSaharaServer.exe");
			string text3 = Path.Combine(dir, "tool\\fh_loader.exe");
			if (!File.Exists(Path.Combine(text, "multi_image_qti.mbn")))
			{
				return officialPackageInfo2;
			}
			if (!File.Exists(text2) || !File.Exists(text3))
			{
				return officialPackageInfo2;
			}
			int imageFileCount = 0;
			try
			{
				imageFileCount = Directory.GetFiles(text).Length;
			}
			catch
			{
			}
			officialPackageInfo2.ImageDir = text;
			officialPackageInfo2.SaharaPath = text2;
			officialPackageInfo2.FhLoaderPath = text3;
			officialPackageInfo2.ImageFileCount = imageFileCount;
			officialPackageInfo2.IsValid = true;
			return officialPackageInfo2;
		}

		public static ArchiveInfo FindArchive7z(string customFile)
		{
			List<string> list = new List<string>();
			if (!string.IsNullOrEmpty(customFile))
			{
				list.Add(customFile.Trim().Trim('"'));
			}
			list.Add(Path.Combine(Config.OfficialDir, "TB323_ZUXOS_2.0.12.088_Tool.7z"));
			try
			{
				DirectoryInfo parent = Directory.GetParent(Config.KitDir);
				if (parent != null)
				{
					list.Add(Path.Combine(parent.FullName, "TB323_ZUXOS_2.0.12.088_Tool.7z"));
				}
			}
			catch
			{
			}
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			if (!string.IsNullOrEmpty(folderPath))
			{
				list.Add(Path.Combine(folderPath, "Downloads\\TB323_ZUXOS_2.0.12.088_Tool.7z"));
				list.Add(Path.Combine(folderPath, "Downloads\\Compressed\\TB323_ZUXOS_2.0.12.088_Tool.7z"));
			}
			string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
			if (!string.IsNullOrEmpty(folderPath2))
			{
				list.Add(Path.Combine(folderPath2, "TB323_ZUXOS_2.0.12.088_Tool.7z"));
			}
			ArchiveInfo archiveInfo = null;
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string item in list)
			{
				if (string.IsNullOrEmpty(item))
				{
					continue;
				}
				string fullPath;
				try
				{
					fullPath = Path.GetFullPath(item);
				}
				catch
				{
					continue;
				}
				if (hashSet.Add(fullPath) && File.Exists(fullPath))
				{
					FileInfo fileInfo = new FileInfo(fullPath);
					bool flag = IsFileLocked(fullPath);
					ArchiveInfo archiveInfo2 = new ArchiveInfo();
					archiveInfo2.FilePath = fullPath;
					archiveInfo2.SizeBytes = fileInfo.Length;
					archiveInfo2.IsComplete = fileInfo.Length == 10048999680L && !flag;
					archiveInfo2.IsLocked = flag;
					ArchiveInfo archiveInfo3 = archiveInfo2;
					if (archiveInfo3.IsComplete)
					{
						return archiveInfo3;
					}
					if (archiveInfo == null || archiveInfo3.SizeBytes > archiveInfo.SizeBytes)
					{
						archiveInfo = archiveInfo3;
					}
				}
			}
			return archiveInfo;
		}

		private static bool IsFileLocked(string path)
		{
			try
			{
				using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
				{
					return false;
				}
			}
			catch
			{
				return true;
			}
		}

		public static bool LaunchNdmDownload(Action<string> log)
		{
			if (!File.Exists(Config.NdmPath))
			{
				if (log != null)
				{
					log("[错误] 找不到 NeatDM.exe：" + Config.NdmPath);
				}
				return false;
			}
			try
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo(Config.NdmPath, "\"https://zsk-cdn.lenovows.com/%E7%9F%A5%E8%AF%86%E5%BA%93/Flash_tool_image/TB323_ZUXOS_2.0.12.088_Tool.7z\"");
				processStartInfo.UseShellExecute = true;
				processStartInfo.WorkingDirectory = Path.GetDirectoryName(Config.NdmPath);
				Process.Start(processStartInfo);
				if (log != null)
				{
					log("[NDM] 已启动 NeatDM 并传入官方 088 下载地址。");
				}
				return true;
			}
			catch (Exception ex)
			{
				if (log != null)
				{
					log("[错误] 启动 NeatDM 失败：" + ex.Message);
				}
				return false;
			}
		}

		public static bool ExtractArchiveSync(string archivePath, Action<int> onProgress, Action<string> log)
		{
			if (!File.Exists(Config.SevenZrPath))
			{
				if (log != null)
				{
					log("[错误] 找不到解压引擎：" + Config.SevenZrPath);
				}
				return false;
			}
			if (!File.Exists(archivePath))
			{
				if (log != null)
				{
					log("[错误] 压缩包不存在：" + archivePath);
				}
				return false;
			}
			string text = Path.Combine(Config.OfficialDir, "TB323_ZUXOS_2.0.12.088_Tool");
			Directory.CreateDirectory(text);
			string args = string.Format("x -y -p\"{0}\" -bsp1 -o\"{1}\" \"{2}\"", "FC(fv:SknR", text, archivePath);
			if (log != null)
			{
				log("[解压] 开始自动解压到：" + text);
			}
			int num = RunStreamingProcess(Config.SevenZrPath, args, Config.ToolsDir, delegate(string line)
			{
				Match match = Regex.Match(line, "\\b(\\d{1,3})%");
				int result;
				if (match.Success && int.TryParse(match.Groups[1].Value, out result) && result >= 0 && result <= 100)
				{
					if (onProgress != null)
					{
						onProgress(result);
					}
				}
				else if (log != null && !string.IsNullOrEmpty(line.Trim()))
				{
					log("[7zr] " + line);
				}
			});
			if (num != 0)
			{
				if (log != null)
				{
					log("[错误] 7zr 解压返回错误码：" + num);
				}
				return false;
			}
			if (onProgress != null)
			{
				onProgress(100);
			}
			OfficialPackageInfo officialPackageInfo = FindOfficialPackage(text);
			if (!officialPackageInfo.IsValid)
			{
				if (log != null)
				{
					log("[错误] 解压结束，但未找到完整的 image\\multi_image_qti.mbn 与 tool 工具。");
				}
				return false;
			}
			if (log != null)
			{
				log("[解压完成] 已验证官方包完整，image 文件数：" + officialPackageInfo.ImageFileCount);
			}
			return true;
		}

		public static AdbDeviceInfo QueryAdbDevice(bool includeRootChecks)
		{
			AdbDeviceInfo adbDeviceInfo = new AdbDeviceInfo();
			adbDeviceInfo.State = AdbConnState.None;
			AdbDeviceInfo adbDeviceInfo2 = adbDeviceInfo;
			if (!File.Exists(Config.AdbPath))
			{
				adbDeviceInfo2.ErrorMessage = "找不到 adb.exe：" + Config.AdbPath;
				return adbDeviceInfo2;
			}
			RunSimpleAdb("start-server", 5000);
			string text = RunSimpleAdb("devices", 5000);
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			string[] array = text.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < array.Length; i++)
			{
				string text2 = array[i].Trim();
				if (text2.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase) || text2.StartsWith("*"))
				{
					continue;
				}
				string[] array2 = Regex.Split(text2, "\\s+");
				if (array2.Length >= 2)
				{
					if (string.Equals(array2[1], "device", StringComparison.OrdinalIgnoreCase))
					{
						num++;
					}
					else if (string.Equals(array2[1], "unauthorized", StringComparison.OrdinalIgnoreCase))
					{
						num2++;
					}
					else if (string.Equals(array2[1], "offline", StringComparison.OrdinalIgnoreCase))
					{
						num3++;
					}
				}
			}
			adbDeviceInfo2.DeviceCount = num;
			if (num == 0)
			{
				if (num2 > 0)
				{
					adbDeviceInfo2.State = AdbConnState.Unauthorized;
				}
				else if (num3 > 0)
				{
					adbDeviceInfo2.State = AdbConnState.Offline;
				}
				else
				{
					adbDeviceInfo2.State = AdbConnState.None;
				}
				return adbDeviceInfo2;
			}
			if (num > 1)
			{
				adbDeviceInfo2.State = AdbConnState.Multiple;
				return adbDeviceInfo2;
			}
			adbDeviceInfo2.State = AdbConnState.Ready;
			adbDeviceInfo2.Model = RunSimpleAdb("shell getprop ro.product.model", 5000).Trim();
			adbDeviceInfo2.SystemVersion = RunSimpleAdb("shell getprop ro.config.lgsi.fp.incremental", 5000).Trim();
			adbDeviceInfo2.BootloaderLocked = RunSimpleAdb("shell getprop ro.boot.flash.locked", 5000).Trim();
			adbDeviceInfo2.VerifiedBootState = RunSimpleAdb("shell getprop ro.boot.verifiedbootstate", 5000).Trim();
			adbDeviceInfo2.SlotSuffix = RunSimpleAdb("shell getprop ro.boot.slot_suffix", 5000).Trim();
			if (includeRootChecks)
			{
				adbDeviceInfo2.KernelRelease = RunSimpleAdb("shell uname -r", 5000).Trim();
				string text3 = RunSimpleAdb("shell cat /proc/modules", 5000);
				string[] array3 = text3.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
				foreach (string text4 in array3)
				{
					if (text4.IndexOf("kernelsu", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						adbDeviceInfo2.HasKernelSuModule = true;
						adbDeviceInfo2.KernelSuModuleLine = text4.Trim();
						break;
					}
				}
				adbDeviceInfo2.SuIdOutput = RunSimpleAdb("shell su -c id", 5000).Trim();
			}
			return adbDeviceInfo2;
		}

		public static bool InstallKsuApk(Action<string> log)
		{
			if (!File.Exists(Config.AdbPath) || !File.Exists(Config.KsuApkPath))
			{
				if (log != null)
				{
					log("[错误] 缺少 adb.exe 或 KSU管理器.apk");
				}
				return false;
			}
			if (log != null)
			{
				log("[安装] 正在通过 ADB 安装 KSU管理器.apk ...");
			}
			int num = RunStreamingProcess(Config.AdbPath, "install -r \"" + Config.KsuApkPath + "\"", Config.KitDir, delegate(string l)
			{
				if (log != null && !string.IsNullOrEmpty(l.Trim()))
				{
					log("[adb] " + l);
				}
			});
			return num == 0;
		}

		private static string RunSimpleAdb(string args, int timeoutMs)
		{
			try
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo(Config.AdbPath, args);
				processStartInfo.UseShellExecute = false;
				processStartInfo.CreateNoWindow = true;
				processStartInfo.RedirectStandardOutput = true;
				processStartInfo.RedirectStandardError = true;
				processStartInfo.StandardOutputEncoding = Encoding.UTF8;
				using (Process process = Process.Start(processStartInfo))
				{
					string text = process.StandardOutput.ReadToEnd();
					if (!process.WaitForExit(timeoutMs))
					{
						try
						{
							process.Kill();
						}
						catch
						{
						}
					}
					return text ?? string.Empty;
				}
			}
			catch
			{
				return string.Empty;
			}
		}

		public static List<EdlPortInfo> Detect9008Ports()
		{
			List<EdlPortInfo> list = new List<EdlPortInfo>();
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			try
			{
				using (ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("SELECT Name FROM Win32_PnPEntity WHERE Name LIKE '%9008%' OR Name LIKE '%QDLoader%'"))
				{
					foreach (ManagementObject item in managementObjectSearcher.Get())
					{
						object obj = item["Name"];
						if (obj == null)
						{
							continue;
						}
						string text = obj.ToString();
						Match match = Regex.Match(text, "\\((COM\\d+)\\)", RegexOptions.IgnoreCase);
						if (match.Success)
						{
							string text2 = match.Groups[1].Value.ToUpperInvariant();
							if (hashSet.Add(text2))
							{
								list.Add(new EdlPortInfo
								{
									PortName = text2,
									DeviceName = text
								});
							}
						}
					}
				}
			}
			catch
			{
			}
			return list;
		}

		public static bool Flash088Full(OfficialPackageInfo pkg, string comPort, Action<int> onProgress, Action<string> log)
		{
			if (pkg == null || !pkg.IsValid)
			{
				if (log != null)
				{
					log("[错误] 官方 088 包无效或不完整。");
				}
				return false;
			}
			if (!RunSahara(pkg, comPort, log))
			{
				return false;
			}
			if (onProgress != null)
			{
				onProgress(5);
			}
			if (log != null)
			{
				log("[2/2] fh_loader 正在写入全部分区 + patch + 设置活动分区（约 5-8 分钟）...");
			}
			string args = string.Format("--port=\\\\.\\{0} --search_path=\"{1}\" --sendxml=rawprogram_save_persist_unsparse0.xml,rawprogram1.xml,rawprogram2.xml,rawprogram3.xml,rawprogram4.xml,rawprogram5.xml --sendxml=patch0.xml,patch1.xml,patch2.xml,patch3.xml,patch4.xml,patch5.xml --setactivepartition=1 --memoryname=ufs --showpercentagecomplete --zlpawarehost=1 --noprompt --reset", comPort, pkg.ImageDir);
			bool sawFinished = false;
			int num = RunStreamingProcess(pkg.FhLoaderPath, args, pkg.RootPath, delegate(string line)
			{
				if (line.IndexOf("All Finished Successfully", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					sawFinished = true;
				}
				Match match = Regex.Match(line, "(\\d+(?:\\.\\d+)?)%");
				double result;
				if (match.Success && double.TryParse(match.Groups[1].Value, out result))
				{
					int obj = Math.Min(99, Math.Max(5, 5 + (int)(result * 0.94)));
					if (onProgress != null)
					{
						onProgress(obj);
					}
				}
				if (log != null && !string.IsNullOrEmpty(line.Trim()))
				{
					log("[fh_loader] " + line);
				}
			});
			if (num != 0 || !sawFinished)
			{
				if (log != null)
				{
					log("[失败] fh_loader 刷写未完成成功（rc=" + num + "）。");
				}
				return false;
			}
			if (onProgress != null)
			{
				onProgress(100);
			}
			return true;
		}

		public static bool FlashRootOnly(OfficialPackageInfo pkg, string comPort, Action<int> onProgress, Action<string> log)
		{
			if (pkg == null || !pkg.IsValid)
			{
				if (log != null)
				{
					log("[错误] 未找到官方 088 包中的 Sahara / fh_loader 工具。");
				}
				return false;
			}
			if (!Config.HasRequiredRootFiles())
			{
				if (log != null)
				{
					log("[错误] 02_root_files 目录文件不完整。");
				}
				return false;
			}
			if (!RunSahara(pkg, comPort, log))
			{
				return false;
			}
			if (onProgress != null)
			{
				onProgress(20);
			}
			if (log != null)
			{
				log("[2/2] 正在写入 init_boot_a (KernelSU) + efisp (免黄字)...");
			}
			string args = string.Format("--port=\\\\.\\{0} --search_path=\"{1}\" --sendxml=rawprogram4.xml --memoryname=ufs --showpercentagecomplete --zlpawarehost=1 --noprompt --reset", comPort, Config.RootFilesDir);
			bool sawFinished = false;
			int num = RunStreamingProcess(pkg.FhLoaderPath, args, Config.RootFilesDir, delegate(string line)
			{
				if (line.IndexOf("All Finished Successfully", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					sawFinished = true;
				}
				Match match = Regex.Match(line, "(\\d+(?:\\.\\d+)?)%");
				double result;
				if (match.Success && double.TryParse(match.Groups[1].Value, out result))
				{
					int obj = Math.Min(99, Math.Max(20, 20 + (int)(result * 0.79)));
					if (onProgress != null)
					{
						onProgress(obj);
					}
				}
				if (log != null && !string.IsNullOrEmpty(line.Trim()))
				{
					log("[fh_loader] " + line);
				}
			});
			if (num != 0 || !sawFinished)
			{
				if (log != null)
				{
					log("[失败] fh_loader 写入 root 失败（rc=" + num + "）。");
				}
				return false;
			}
			if (onProgress != null)
			{
				onProgress(100);
			}
			return true;
		}

		private static bool RunSahara(OfficialPackageInfo pkg, string comPort, Action<string> log)
		{
			if (log != null)
			{
				log("[1/2] Sahara 引导中（" + comPort + "）...");
			}
			string args = string.Format("-p \\\\.\\{0} -s 36:multi_image_qti.mbn -s 37:multi_image.mbn -s 21:xbl_sc.elf -s 60:signed_firmware_soc_view.elf -s 59:sequencer_ram.elf -s 61:tme_config.elf -s 13:prog_firehose_ddr.elf -s 38:xbl_config_devprg.elf -b .\\", comPort);
			int num = RunStreamingProcess(pkg.SaharaPath, args, pkg.ImageDir, delegate(string line)
			{
				if (log != null && !string.IsNullOrEmpty(line.Trim()))
				{
					log("[Sahara] " + line);
				}
			});
			if (num != 0)
			{
				if (log != null)
				{
					log("[失败] Sahara 引导失败（rc=" + num + "），请确认平板处于 9008 模式且端口号正确。");
				}
				return false;
			}
			return true;
		}

		private static int RunStreamingProcess(string exePath, string args, string workDir, Action<string> onLine)
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo(exePath, args);
			processStartInfo.UseShellExecute = false;
			processStartInfo.CreateNoWindow = true;
			processStartInfo.WorkingDirectory = workDir;
			processStartInfo.RedirectStandardOutput = true;
			processStartInfo.RedirectStandardError = true;
			Process p = Process.Start(processStartInfo);
			try
			{
				object lockObj = new object();
				Thread thread = new Thread((ThreadStart)delegate
				{
					ReadStreamChunks(p.StandardOutput, onLine, lockObj);
				});
				Thread thread2 = new Thread((ThreadStart)delegate
				{
					ReadStreamChunks(p.StandardError, onLine, lockObj);
				});
				thread.IsBackground = true;
				thread2.IsBackground = true;
				thread.Start();
				thread2.Start();
				p.WaitForExit();
				thread.Join(2000);
				thread2.Join(2000);
				return p.ExitCode;
			}
			finally
			{
				if (p != null)
				{
					((IDisposable)p).Dispose();
				}
			}
		}

		private static void ReadStreamChunks(StreamReader reader, Action<string> onLine, object lockObj)
		{
			char[] array = new char[512];
			StringBuilder stringBuilder = new StringBuilder();
			while (true)
			{
				int num = reader.Read(array, 0, array.Length);
				if (num <= 0)
				{
					break;
				}
				for (int i = 0; i < num; i++)
				{
					char c = array[i];
					if (c == '\r' || c == '\n')
					{
						if (stringBuilder.Length <= 0)
						{
							continue;
						}
						string obj = stringBuilder.ToString();
						stringBuilder.Length = 0;
						if (onLine != null)
						{
							lock (lockObj)
							{
								onLine(obj);
							}
						}
					}
					else
					{
						stringBuilder.Append(c);
					}
				}
			}
			if (stringBuilder.Length > 0 && onLine != null)
			{
				lock (lockObj)
				{
					onLine(stringBuilder.ToString());
				}
			}
		}
	}
}
