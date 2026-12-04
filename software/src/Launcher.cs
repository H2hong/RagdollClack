using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("RagdollClack")]
[assembly: AssemblyDescription("RagdollClack Launcher")]
[assembly: AssemblyCompany("RagdollClack")]
[assembly: AssemblyProduct("RagdollClack")]
[assembly: AssemblyCopyright("Copyright (c) 2026 RagdollClack (MIT License)")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.1.1.0")]

namespace RagdollClackLauncher
{
    internal static class LauncherProgram
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string rootDir = AppDomain.CurrentDomain.BaseDirectory;
            string softwareDir = Path.Combine(rootDir, "software");
            string targetExe = Path.Combine(softwareDir, "RagdollClack.exe");

            if (!File.Exists(targetExe))
            {
                MessageBox.Show(
                    "未找到主程序：software\\RagdollClack.exe\n\n请确认 software 文件夹与本启动器位于同一目录。",
                    "RagdollClack",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = targetExe,
                    WorkingDirectory = softwareDir,
                    Arguments = JoinArgs(args),
                    UseShellExecute = false
                };
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "启动 RagdollClack 失败：\n" + ex.Message,
                    "RagdollClack",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private static string JoinArgs(string[] args)
        {
            if (args == null || args.Length == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < args.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                string a = args[i] ?? "";
                if (a.Length == 0 || a.IndexOfAny(new[] { ' ', '\t', '"' }) >= 0)
                {
                    sb.Append('"').Append(a.Replace("\"", "\\\"")).Append('"');
                }
                else
                {
                    sb.Append(a);
                }
            }
            return sb.ToString();
        }
    }
}
