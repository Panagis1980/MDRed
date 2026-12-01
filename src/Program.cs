namespace MDRed
{
    internal static class Program
    {
        /// <summary>The main entry point for the application.</summary>
        [STAThread]
        static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();
            // MDREd.exe file.mdr opens the image (for "Open with" in Explorer)
            Application.Run(new MainForm(args.Length > 0 ? args[0] : null));
        }
    }
}
