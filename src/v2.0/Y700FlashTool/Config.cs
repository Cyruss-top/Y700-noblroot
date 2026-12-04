using System;
using System.IO;

namespace Y700FlashTool
{
	internal static class Config
	{
		public const string AppTitle = "Y700 五代免解BL 一键刷机工具";

		public const string Version = "2.0";

		public const string Author = "闲鱼：菠萝味的鱼";

		public const string Slogan = "独家开发 · 最简单的一键自动化工具";

		public const string Copyright = "Copyright (C) 2026 菠萝味的鱼  All Rights Reserved";

		public const string DownloadUrlRaw = "https://zsk-cdn.lenovows.com/知识库/Flash_tool_image/TB323_ZUXOS_2.0.12.088_Tool.7z";

		public const string DownloadUrlEncoded = "https://zsk-cdn.lenovows.com/%E7%9F%A5%E8%AF%86%E5%BA%93/Flash_tool_image/TB323_ZUXOS_2.0.12.088_Tool.7z";

		public const string ArchiveName = "TB323_ZUXOS_2.0.12.088_Tool.7z";

		public const string ArchivePassword = "FC(fv:SknR";

		public const long ExpectedArchiveSize = 10048999680L;

		public const string ExpectedModel = "TB323FU";

		public const string ExpectedVersion = "ZUXOS_2.0.12.088_260610_PRC";

		public const string ExpectedKernel = "6.12.30-android16-5-g1750f757fabe-ab13938768-4k";

		public static string KitDir
		{
			get
			{
				string environmentVariable = Environment.GetEnvironmentVariable("Y700_KIT");
				if (!string.IsNullOrEmpty(environmentVariable) && Directory.Exists(environmentVariable))
				{
					return environmentVariable.TrimEnd('\\', '/');
				}
				return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
			}
		}

		public static string RootFilesDir
		{
			get
			{
				return Path.Combine(KitDir, "02_root_files");
			}
		}

		public static string OfficialDir
		{
			get
			{
				return Path.Combine(KitDir, "03_088_official");
			}
		}

		public static string ToolsDir
		{
			get
			{
				return Path.Combine(KitDir, "04_tools");
			}
		}

		public static string AdbPath
		{
			get
			{
				return Path.Combine(ToolsDir, "adb\\adb.exe");
			}
		}

		public static string NdmPath
		{
			get
			{
				return Path.Combine(ToolsDir, "ndm\\NeatDM.exe");
			}
		}

		public static string SevenZrPath
		{
			get
			{
				return Path.Combine(ToolsDir, "7zr.exe");
			}
		}

		public static string KsuApkPath
		{
			get
			{
				return Path.Combine(ToolsDir, "apks\\KSU管理器.apk");
			}
		}

		public static string VioletToolPath
		{
			get
			{
				return Path.Combine(ToolsDir, "紫罗兰工具箱V3.2.exe");
			}
		}

		public static bool HasRequiredRootFiles()
		{
			if (File.Exists(Path.Combine(RootFilesDir, "y7005ksu.img")) && File.Exists(Path.Combine(RootFilesDir, "efisp_generic_nolog_nosn(1).efi")))
			{
				return File.Exists(Path.Combine(RootFilesDir, "rawprogram4.xml"));
			}
			return false;
		}
	}
}
