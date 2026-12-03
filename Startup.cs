using System;
using System.Windows.Forms;
using Microsoft.Win32;

static class Startup {
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "LGTV Volume Companion";
    static string Command { get { return "\"" + Application.ExecutablePath + "\" --background"; } }
    internal static void AddMenuItem(ContextMenuStrip menu){
        var item = new ToolStripMenuItem("Start with Windows");
        menu.Items.Add(item);
        menu.Opening += delegate {
            try {
                using(var run = Registry.CurrentUser.OpenSubKey(Key)){
                    item.Checked = run != null && string.Equals(run.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase);
                }
                item.Enabled = true;
            } catch(System.Security.SecurityException){ item.Enabled = false; }
              catch(UnauthorizedAccessException){ item.Enabled = false; }
        };
        item.Click += delegate {
            try {
                using(var run = Registry.CurrentUser.CreateSubKey(Key)){
                    if(item.Checked) run.DeleteValue(Name,false);
                    else run.SetValue(Name,Command,RegistryValueKind.String);
                }
                item.Checked = !item.Checked;
            } catch(Exception ex){
                MessageBox.Show(ex.Message,Name,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        };
    }
}
