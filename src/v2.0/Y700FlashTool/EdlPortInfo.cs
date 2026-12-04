namespace Y700FlashTool
{
	internal sealed class EdlPortInfo
	{
		public string PortName;

		public string DeviceName;

		public override string ToString()
		{
			if (!string.IsNullOrEmpty(DeviceName))
			{
				return PortName + "  (" + DeviceName + ")";
			}
			return PortName;
		}
	}
}
