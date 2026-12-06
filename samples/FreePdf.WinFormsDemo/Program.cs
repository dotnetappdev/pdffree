namespace FreePdf.WinFormsDemo;

internal static class Program
{
    /// <summary>Starts the demo; a PDF path on the command line is opened straight away.</summary>
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new DemoForm(args.Length > 0 ? args[0] : null));
    }
}
