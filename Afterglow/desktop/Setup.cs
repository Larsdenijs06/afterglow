// Installatieprogramma van Afterglow: pakt de app uit voor deze gebruiker (geen beheerder nodig), maakt snelkoppelingen
// en meldt zich aan bij "Geinstalleerde apps". Met /remove verwijdert het alles weer.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
[assembly: AssemblyTitle("Afterglow installeren")]
[assembly: AssemblyVersion("1.0.0.0")]
static class Setup {
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string Dir = Path.Combine(Local, "Programs", "Afterglow"), Exe = Path.Combine(Dir, "Afterglow.exe"), Data = Path.Combine(Local, "Afterglow");
    [System.Runtime.InteropServices.DllImport("shell32.dll")] static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);
    static readonly string Desk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Afterglow.lnk"), Start = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Afterglow.lnk");
    const string Un = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Afterglow";

    [STAThread] static int Main(string[] a) {
        bool quiet = Array.IndexOf(a, "/quiet") >= 0; Application.EnableVisualStyles();
        try { if (Array.IndexOf(a, "/remove") >= 0) return Remove(quiet); if (quiet) { Install(); Process.Start(Exe); return 0; } Application.Run(Window()); return 0; }
        catch (Exception e) { if (quiet) Console.Error.WriteLine(e); else MessageBox.Show("Het is niet gelukt.\n\n" + e.Message, "Afterglow"); return 1; }
    }
    static void StopApp() {
        foreach (var p in Process.GetProcessesByName("Afterglow")) try { if (string.Equals(p.MainModule.FileName, Exe, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(4000); } } catch { }
        Thread.Sleep(300);
    }
    static void Install() {
        StopApp(); var app = Path.Combine(Dir, "app"); if (Directory.Exists(app)) Directory.Delete(app, true); Directory.CreateDirectory(Dir); long size = 0; foreach (var i in Directory.GetFiles(Dir, "afterglow-*.ico")) File.Delete(i);
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip")) using (var z = new ZipArchive(s))
            foreach (var e in z.Entries) { var f = Path.GetFullPath(Path.Combine(Dir, e.FullName)); if (!f.StartsWith(Dir + "\\") || e.Name == "") continue; Directory.CreateDirectory(Path.GetDirectoryName(f)); e.ExtractToFile(f, true); size += e.Length; }
        var un = Path.Combine(Dir, "Afterglow verwijderen.exe"); File.Copy(Application.ExecutablePath, un, true); Link(Desk); Link(Start); SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); // Windows haalt het nieuwe pictogram op
        using (var k = Registry.CurrentUser.CreateSubKey(Un)) { k.SetValue("DisplayName", "Afterglow"); k.SetValue("DisplayIcon", Exe); k.SetValue("DisplayVersion", "1.0"); k.SetValue("Publisher", "Gemaakt door Lars"); k.SetValue("InstallLocation", Dir); k.SetValue("UninstallString", "\"" + un + "\" /remove"); k.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); }
    }
    static void Link(string path) { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); var l = sh.CreateShortcut(path); l.TargetPath = Exe; l.WorkingDirectory = Dir; l.Description = "Je muziek als platenkast"; var ico = Directory.GetFiles(Dir, "afterglow-*.ico"); if (ico.Length > 0) l.IconLocation = ico[0] + ",0"; // elke versie van het logo heeft een eigen bestandsnaam, anders blijft Windows het oude tonen
        l.Save(); }
    static int Remove(bool quiet) {
        if (!quiet && MessageBox.Show("Afterglow van deze pc verwijderen?\nJe dagboek en instellingen in de app gaan ook weg. Je Spotify blijft zoals hij is.", "Afterglow", MessageBoxButtons.OKCancel) != DialogResult.OK) return 0;
        StopApp(); foreach (var f in new[] { Desk, Start }) if (File.Exists(f)) File.Delete(f);
        Registry.CurrentUser.DeleteSubKeyTree(Un, false); using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) k.DeleteValue("Afterglow", false);
        Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & rd /s /q \"" + Dir + "\" & rd /s /q \"" + Data + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }); return 0;
    }
    static Form Window() {
        Color paper = ColorTranslator.FromHtml("#2a1a3a"), ink = ColorTranslator.FromHtml("#fbf1e6"), pop = ColorTranslator.FromHtml("#ffb54d");
        var f = new Form { Text = "Afterglow installeren", ClientSize = new Size(520, 300), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen, BackColor = paper, ForeColor = ink, AutoScaleMode = AutoScaleMode.Dpi, Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) };
        var t = new Label { Text = "Afterglow", Font = new Font("Segoe UI Semibold", 34), AutoSize = true, Location = new Point(28, 26) }; var s = new Label { Text = "Je Spotify als platenkast, in een eigen venster.\nJe krijgt een snelkoppeling op je bureaublad en in Start.", Font = new Font("Segoe UI", 11), AutoSize = true, Location = new Point(34, 106) };
        var b = new Button { Text = "Installeren", Font = new Font("Segoe UI Semibold", 12), Size = new Size(180, 48), Location = new Point(34, 208), FlatStyle = FlatStyle.Flat, BackColor = pop, ForeColor = Color.Black }; b.FlatAppearance.BorderSize = 0; bool done = false;
        b.Click += delegate { if (done) { Process.Start(Exe); f.Close(); return; } b.Enabled = false; s.Text = "Bezig met installeren…"; f.Refresh(); try { Install(); done = true; s.Text = "Klaar. Afterglow staat op je bureaublad."; b.Text = "Openen"; } catch (Exception e) { s.Text = "Niet gelukt: " + e.Message; } b.Enabled = true; };
        f.AcceptButton = b; f.Controls.AddRange(new Control[] { t, s, b }); return f;
    }
}
