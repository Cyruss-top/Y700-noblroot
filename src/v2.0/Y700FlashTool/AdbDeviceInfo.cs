namespace Y700FlashTool
{
	internal sealed class AdbDeviceInfo
	{
		public AdbConnState State;

		public int DeviceCount;

		public string Model;

		public string SystemVersion;

		public string BootloaderLocked;

		public string VerifiedBootState;

		public string SlotSuffix;

		public string KernelRelease;

		public bool HasKernelSuModule;

		public string KernelSuModuleLine;

		public string SuIdOutput;

		public string ErrorMessage;
	}
}
