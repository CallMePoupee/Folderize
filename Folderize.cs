using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyTitle("Folderize")]
[assembly: AssemblyProduct("Folderize")]
[assembly: ComVisible(false)]

namespace Folderize
{
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214e8-0000-0000-c000-000000000046")]
    internal interface IShellExtInit
    {
        [PreserveSig]
        int Initialize(IntPtr pidlFolder, IntPtr pdtobj, IntPtr hkeyProgID);
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214e4-0000-0000-c000-000000000046")]
    internal interface IContextMenu
    {
        [PreserveSig]
        int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);

        [PreserveSig]
        int InvokeCommand(IntPtr pici);

        [PreserveSig]
        int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
    }

    internal enum FolderChoice
    {
        Add,
        CreateNew,
        Cancel
    }

    internal enum ConflictChoice
    {
        Replace,
        KeepBoth,
        Skip,
        Cancel
    }

    internal interface IPrompt
    {
        FolderChoice FolderExists(string existingName, string newName);
        FolderChoice FileBlocks(string fileName, string newName);
        ConflictChoice Conflict(string fileName);
        void Progress(int index, int total, string name);
    }

    internal sealed class MoveResult
    {
        public int Moved;
        public int Skipped;
        public bool Cancelled;
        public bool CreatedFolder;
        public string Destination;
        public string Error;
        public List<string> NotMoved = new List<string>();
    }

    internal static class Names
    {
        static readonly string[] Reserved = new string[]
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        public static bool IsReserved(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name;
            int dot = n.IndexOf('.');
            if (dot >= 0) n = n.Substring(0, dot);
            n = n.TrimEnd(' ', '.').ToUpperInvariant();
            for (int i = 0; i < Reserved.Length; i++)
            {
                if (n == Reserved[i]) return true;
            }
            return false;
        }

        public static string FolderNameFromFile(string path)
        {
            string file = Path.GetFileName(path);
            if (string.IsNullOrEmpty(file)) return "dossier";
            int dot = file.LastIndexOf('.');
            string stem = (dot <= 0) ? file : file.Substring(0, dot);
            stem = stem.TrimEnd(' ', '.');
            if (stem.Length == 0) stem = file.Trim(' ', '.');
            if (stem.Length == 0) stem = "dossier";
            if (IsReserved(stem)) stem = stem + " (1)";
            return stem;
        }

        public static string MenuCaption(string folderName)
        {
            string shown = folderName == null ? "" : folderName.Replace("&", "&&");
            if (shown.Length > 120) shown = shown.Substring(0, 117) + "...";
            return Lang.F("menu", shown);
        }

        public static void SplitFileName(string file, out string stem, out string ext)
        {
            int dot = file.LastIndexOf('.');
            if (dot <= 0)
            {
                stem = file;
                ext = "";
            }
            else
            {
                stem = file.Substring(0, dot);
                ext = file.Substring(dot);
            }
        }

        public static bool PathsEqual(string a, string b)
        {
            if (a == null || b == null) return false;
            try
            {
                a = Path.GetFullPath(a).TrimEnd('\\');
                b = Path.GetFullPath(b).TrimEnd('\\');
            }
            catch
            {
            }
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal static class Mover
    {
        public static string NextFolderName(string parent, string baseName)
        {
            for (int n = 1; n < 10000; n++)
            {
                string candidate = baseName + " (" + n.ToString(CultureInfo.InvariantCulture) + ")";
                string path = Path.Combine(parent, candidate);
                if (!Directory.Exists(path) && !File.Exists(path)) return candidate;
            }
            throw new IOException("nofree");
        }

        public static string NextFilePath(string folder, string fileName)
        {
            string stem;
            string ext;
            Names.SplitFileName(fileName, out stem, out ext);
            for (int n = 1; n < 10000; n++)
            {
                string candidate = stem + " (" + n.ToString(CultureInfo.InvariantCulture) + ")" + ext;
                string path = Path.Combine(folder, candidate);
                if (!File.Exists(path) && !Directory.Exists(path)) return path;
            }
            throw new IOException("nofree");
        }

        public static MoveResult Run(string anchor, IList<string> files, IPrompt prompt)
        {
            MoveResult result = new MoveResult();
            if (prompt == null) prompt = new SilentPrompt();
            if (string.IsNullOrEmpty(anchor) || !File.Exists(anchor) || Directory.Exists(anchor))
            {
                result.Error = "anchor";
                return result;
            }

            string anchorFull = Path.GetFullPath(anchor);
            List<string> unique = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> incoming = new List<string>();
            incoming.Add(anchorFull);
            if (files != null)
            {
                for (int i = 0; i < files.Count; i++) incoming.Add(files[i]);
            }
            for (int i = 0; i < incoming.Count; i++)
            {
                string raw = incoming[i];
                if (string.IsNullOrEmpty(raw)) continue;
                string full;
                try { full = Path.GetFullPath(raw); }
                catch { continue; }
                if (!seen.Add(full)) continue;
                if (Directory.Exists(full)) continue;
                if (!File.Exists(full))
                {
                    result.NotMoved.Add(full);
                    continue;
                }
                unique.Add(full);
            }
            if (unique.Count == 0)
            {
                result.Error = "nofiles";
                return result;
            }

            string parent = Path.GetDirectoryName(anchorFull);
            string baseName = Names.FolderNameFromFile(anchorFull);
            string dest = Path.Combine(parent, baseName);
            string parked = null;
            string parkedName = null;
            bool createdNew = false;

            try
            {
                if (Directory.Exists(dest))
                {
                    string next = NextFolderName(parent, baseName);
                    FolderChoice choice = prompt.FolderExists(baseName, next);
                    if (choice == FolderChoice.Cancel)
                    {
                        result.Cancelled = true;
                        return result;
                    }
                    if (choice == FolderChoice.CreateNew)
                        dest = Path.Combine(parent, next);
                }
                else if (File.Exists(dest))
                {
                    bool movingBlocker = false;
                    for (int i = 0; i < unique.Count; i++)
                    {
                        if (Names.PathsEqual(unique[i], dest)) { movingBlocker = true; break; }
                    }
                    if (movingBlocker)
                    {
                        parkedName = Path.GetFileName(dest);
                        parked = Park(dest);
                        for (int i = 0; i < unique.Count; i++)
                        {
                            if (Names.PathsEqual(unique[i], dest) || Names.PathsEqual(unique[i], Path.Combine(parent, parkedName)))
                                unique[i] = parked;
                        }
                    }
                    else
                    {
                        string next = NextFolderName(parent, baseName);
                        FolderChoice choice = prompt.FileBlocks(baseName, next);
                        if (choice != FolderChoice.CreateNew)
                        {
                            result.Cancelled = true;
                            return result;
                        }
                        dest = Path.Combine(parent, next);
                    }
                }

                createdNew = !Directory.Exists(dest);
                Directory.CreateDirectory(dest);
                result.CreatedFolder = createdNew;
                result.Destination = dest;

                bool cancelRest = false;
                for (int i = 0; i < unique.Count; i++)
                {
                    string src = unique[i];
                    prompt.Progress(i + 1, unique.Count, Path.GetFileName(src));
                    if (cancelRest)
                    {
                        result.NotMoved.Add(src);
                        continue;
                    }
                    string desired = (parked != null && Names.PathsEqual(src, parked)) ? parkedName : Path.GetFileName(src);
                    string target = Path.Combine(dest, desired);
                    if (Names.PathsEqual(src, target))
                    {
                        result.Moved++;
                        continue;
                    }
                    if (File.Exists(target))
                    {
                        ConflictChoice c = prompt.Conflict(desired);
                        if (c == ConflictChoice.Cancel)
                        {
                            cancelRest = true;
                            result.Cancelled = true;
                            result.NotMoved.Add(src);
                            continue;
                        }
                        if (c == ConflictChoice.Skip)
                        {
                            result.Skipped++;
                            continue;
                        }
                        if (c == ConflictChoice.KeepBoth)
                            target = NextFilePath(dest, desired);
                        else
                            DeleteForce(target);
                    }
                    try
                    {
                        MoveSmart(src, target);
                        result.Moved++;
                        if (parked != null && Names.PathsEqual(src, parked)) parked = null;
                    }
                    catch (Exception ex)
                    {
                        result.NotMoved.Add(src + " — " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
            }
            finally
            {
                if (parked != null && File.Exists(parked))
                {
                    string back = Path.Combine(parent, parkedName);
                    try
                    {
                        if (!File.Exists(back) && !Directory.Exists(back))
                            MoveSmart(parked, back);
                    }
                    catch
                    {
                    }
                }
                if (result.Moved == 0 && createdNew && Directory.Exists(dest))
                {
                    try
                    {
                        if (Directory.GetFileSystemEntries(dest).Length == 0)
                        {
                            Directory.Delete(dest);
                            result.Destination = null;
                            result.CreatedFolder = false;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            return result;
        }

        static string Park(string file)
        {
            string dir = Path.GetDirectoryName(file);
            string name = Path.GetFileName(file);
            for (int i = 0; i < 10000; i++)
            {
                string n = name + ".~mtnf" + (i == 0 ? "" : i.ToString(CultureInfo.InvariantCulture));
                string p = Path.Combine(dir, n);
                if (!File.Exists(p) && !Directory.Exists(p))
                {
                    MoveSmart(file, p);
                    return p;
                }
            }
            throw new IOException("park");
        }

        static void DeleteForce(string path)
        {
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
        }

        public static void MoveSmart(string src, string dst)
        {
            string root1 = Path.GetPathRoot(src);
            string root2 = Path.GetPathRoot(dst);
            if (!string.Equals(root1, root2, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(src, dst, false);
                File.SetAttributes(src, FileAttributes.Normal);
                File.Delete(src);
                return;
            }
            File.Move(src, dst);
        }
    }

    internal sealed class SilentPrompt : IPrompt
    {
        public FolderChoice FolderExists(string existingName, string newName) { return FolderChoice.Cancel; }
        public FolderChoice FileBlocks(string fileName, string newName) { return FolderChoice.Cancel; }
        public ConflictChoice Conflict(string fileName) { return ConflictChoice.Skip; }
        public void Progress(int index, int total, string name) { }
    }

    internal sealed class ScriptPrompt : IPrompt
    {
        public FolderChoice OnFolder = FolderChoice.Add;
        public FolderChoice OnBlock = FolderChoice.CreateNew;
        public ConflictChoice OnConflict = ConflictChoice.KeepBoth;
        public bool ApplyAll = true;
        int conflicts;

        public FolderChoice FolderExists(string existingName, string newName) { return OnFolder; }
        public FolderChoice FileBlocks(string fileName, string newName) { return OnBlock; }
        public ConflictChoice Conflict(string fileName)
        {
            conflicts++;
            if (!ApplyAll && conflicts > 1) return ConflictChoice.Skip;
            return OnConflict;
        }
        public void Progress(int index, int total, string name) { }
    }

    internal sealed class DialogPrompt : IPrompt
    {
        ConflictChoice? remembered;
        ProgressForm progress;

        public FolderChoice FolderExists(string existingName, string newName)
        {
            string[] labels = new string[]
            {
                Lang.T("add"),
                Lang.F("create", newName),
                Lang.T("cancel")
            };
            int pick = ChoiceDialog.ShowInk(Lang.T("existsTitle"), Lang.F("existsText", existingName), labels, false, 0, 2);
            if (pick == 0) return FolderChoice.Add;
            if (pick == 1) return FolderChoice.CreateNew;
            return FolderChoice.Cancel;
        }

        public FolderChoice FileBlocks(string fileName, string newName)
        {
            string[] labels = new string[]
            {
                Lang.F("create", newName),
                Lang.T("cancel")
            };
            int pick = ChoiceDialog.Show(Lang.T("blockTitle"), Lang.F("blockText", fileName, newName), labels, false, 0, 1);
            if (pick == 0) return FolderChoice.CreateNew;
            return FolderChoice.Cancel;
        }

        public ConflictChoice Conflict(string fileName)
        {
            if (remembered.HasValue) return remembered.Value;
            string[] labels = new string[]
            {
                Lang.T("keep"),
                Lang.T("replace"),
                Lang.T("skip"),
                Lang.T("cancel")
            };
            bool apply;
            int pick = ChoiceDialog.ShowChecked(Lang.T("conflictTitle"), Lang.F("conflictText", fileName), labels, Lang.T("applyAll"), out apply, 0, 3);
            ConflictChoice choice = ConflictChoice.Cancel;
            if (pick == 0) choice = ConflictChoice.KeepBoth;
            else if (pick == 1) choice = ConflictChoice.Replace;
            else if (pick == 2) choice = ConflictChoice.Skip;
            if (apply && choice != ConflictChoice.Cancel) remembered = choice;
            return choice;
        }

        public void Progress(int index, int total, string name)
        {
            if (total < 25) return;
            if (progress == null || progress.IsDisposed)
            {
                progress = new ProgressForm();
                progress.Show();
            }
            progress.Update(index, total, name);
            Application.DoEvents();
            if (index >= total)
            {
                progress.Close();
                progress = null;
            }
        }
    }

    internal static class AppFont
    {
        static bool loaded;
        static PrivateFontCollection iconFaces;
        static PrivateFontCollection textFaces;
        static FontFamily boldFamily;

        [DllImport("gdi32.dll")]
        static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, ref uint pcFonts);

        public static Font Regular(float size)
        {
            return Face("FF Kaytek Rounded", size);
        }

        public static Font Medium(float size)
        {
            return Face("FF Kaytek Rounded Medium", size);
        }

        public static Font SemiBold(float size)
        {
            Ensure();
            if (boldFamily != null)
                return new Font(boldFamily, size, FontStyle.Regular, GraphicsUnit.Point);
            return Face("FF Kaytek Rounded", size);
        }

        public static void DrawTitle(Graphics g, string text, Font font, Rectangle bounds, Color color, bool rtl, float rise)
        {
            TextRenderingHint hint = rise == 0f ? TextRenderingHint.AntiAliasGridFit : TextRenderingHint.AntiAlias;
            DrawFitted(g, text, font, bounds, color, rtl, rise, hint);
        }

        static void DrawFitted(Graphics g, string text, Font font, Rectangle bounds, Color color, bool rtl, float rise, TextRenderingHint hint)
        {
            TextRenderingHint previous = g.TextRenderingHint;
            g.TextRenderingHint = hint;
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat())
            {
                StringFormatFlags flags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                if (rtl) flags |= StringFormatFlags.DirectionRightToLeft;
                format.FormatFlags = flags;
                format.Alignment = StringAlignment.Near;
                format.LineAlignment = StringAlignment.Center;
                format.Trimming = StringTrimming.EllipsisCharacter;
                format.HotkeyPrefix = HotkeyPrefix.None;
                RectangleF box = new RectangleF(bounds.X, bounds.Y - rise, bounds.Width, bounds.Height);
                g.DrawString(text ?? "", font, brush, box, format);
            }
            g.TextRenderingHint = previous;
        }

        public static Font Icon(float size)
        {
            EnsureIcons();
            if (iconFaces != null && iconFaces.Families.Length > 0)
                return new Font(iconFaces.Families[0], size, FontStyle.Regular, GraphicsUnit.Point);
            return Face("Font Awesome 7 Free Solid", size);
        }

        public static void DrawIcon(Graphics g, string glyph, float size, Rectangle bounds, Color color)
        {
            TextRenderingHint previous = g.TextRenderingHint;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (Font font = Icon(size))
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                g.DrawString(glyph, font, brush, new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height), format);
            }
            g.TextRenderingHint = previous;
        }

        static void EnsureIcons()
        {
            if (iconFaces != null) return;
            string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string path = Path.Combine(dir, "fonts", "Font Awesome 7 Free-Solid-900.otf");
            if (!File.Exists(path)) return;
            iconFaces = new PrivateFontCollection();
            iconFaces.AddFontFile(path);
        }

        public static Font Face(string family, float size)
        {
            Ensure();
            Font made = new Font(family, size, FontStyle.Regular, GraphicsUnit.Point);
            if (string.Equals(made.FontFamily.Name, family, StringComparison.OrdinalIgnoreCase)) return made;
            made.Dispose();
            return new Font(SystemFonts.MessageBoxFont.FontFamily, size, FontStyle.Regular, GraphicsUnit.Point);
        }

        static void Ensure()
        {
            if (loaded) return;
            loaded = true;
            string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string fonts = Path.Combine(dir, "fonts");
            if (!Directory.Exists(fonts)) fonts = dir;
            string[] names = new string[]
            {
                "KaytekRounded-Regular.ttf",
                "KaytekRounded-Medium.ttf",
                "KaytekRounded-Bold.ttf",
                "Font Awesome 7 Free-Solid-900.otf"
            };
            for (int i = 0; i < names.Length; i++)
            {
                string path = Path.Combine(fonts, names[i]);
                if (!File.Exists(path)) continue;
                try
                {
                    byte[] data = File.ReadAllBytes(path);
                    IntPtr mem = Marshal.AllocCoTaskMem(data.Length);
                    Marshal.Copy(data, 0, mem, data.Length);
                    uint count = 0;
                    AddFontMemResourceEx(mem, (uint)data.Length, IntPtr.Zero, ref count);
                }
                catch
                {
                }
            }
            string boldPath = Path.Combine(fonts, "KaytekRounded-Bold.ttf");
            if (File.Exists(boldPath))
            {
                try
                {
                    textFaces = new PrivateFontCollection();
                    textFaces.AddFontFile(boldPath);
                    if (textFaces.Families.Length > 0)
                        boldFamily = textFaces.Families[0];
                }
                catch
                {
                }
            }
        }
    }

    internal class ChromeForm : Form
    {
        public ChromeForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            BackColor = InstallDraw.Cream;
            ForeColor = InstallDraw.Ink;
            Font = AppFont.Regular(11f);
            AutoScaleMode = AutoScaleMode.None;
            MaximizeBox = false;
            MinimizeBox = false;
            DoubleBuffered = true;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;
                cp.Style |= 0x00020000;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int pref = 2;
                Native.DwmSetWindowAttribute(Handle, 33, ref pref, 4);
            }
            catch
            {
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LockClient(this, ClientSize);
        }

        public static void LockClient(Form form, Size client)
        {
            form.MaximumSize = client;
            form.MinimumSize = client;
            form.ClientSize = client;
        }
    }

    internal static class AppDialog
    {
        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons)
        {
            using (ChromeForm form = new ChromeForm())
            {
                form.Text = caption ?? "";
                form.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                form.ShowInTaskbar = false;
                form.ShowIcon = true;
                AppImages.Apply(form);
                if (Lang.Current() == "ar")
                {
                    form.RightToLeft = RightToLeft.Yes;
                    form.RightToLeftLayout = true;
                }
                Label msg = new Label();
                msg.Font = AppFont.Regular(11f);
                msg.BackColor = InstallDraw.Cream;
                msg.ForeColor = InstallDraw.Ink;
                msg.Text = text ?? "";
                int inner = 440;
                Size measured = TextRenderer.MeasureText(msg.Text, msg.Font, new Size(inner, 0), TextFormatFlags.WordBreak);
                int height = Math.Min(Math.Max(measured.Height + 6, 36), 420);
                msg.SetBounds(18, 64, inner, height);
                form.Controls.Add(msg);
                int y = 64 + height + 16;
                if (buttons == MessageBoxButtons.YesNo)
                {
                    InstallButton yes = new InstallButton();
                    yes.Font = AppFont.Medium(10.5f);
                    yes.Text = YesNo(true);
                    yes.Primary = true;
                    yes.DialogResult = DialogResult.Yes;
                    InstallButton no = new InstallButton();
                    no.Font = AppFont.Medium(10.5f);
                    no.Text = YesNo(false);
                    no.DialogResult = DialogResult.No;
                    int bw = 120;
                    no.SetBounds(18 + inner - bw, y, bw, 34);
                    yes.SetBounds(no.Left - 8 - bw, y, bw, 34);
                    form.Controls.Add(yes);
                    form.Controls.Add(no);
                    form.AcceptButton = yes;
                    form.CancelButton = no;
                    y += 48;
                }
                else
                {
                    InstallButton ok = new InstallButton();
                    ok.Font = AppFont.Medium(10.5f);
                    ok.Text = Lang.T("close");
                    ok.Primary = true;
                    ok.DialogResult = DialogResult.OK;
                    ok.SetBounds(18 + inner - 130, y, 130, 34);
                    form.Controls.Add(ok);
                    form.AcceptButton = ok;
                    form.CancelButton = ok;
                    y += 48;
                }
                form.ClientSize = new Size(inner + 36, y);
                InstallCaption.Mount(form, false, true);
                return form.ShowDialog(owner);
            }
        }

        static string YesNo(bool yes)
        {
            string code = Lang.Current();
            if (code == "fr") return yes ? "Oui" : "Non";
            if (code == "es") return yes ? "Sí" : "No";
            if (code == "de") return yes ? "Ja" : "Nein";
            if (code == "it") return yes ? "Sì" : "No";
            if (code == "pt" || code == "pt-BR") return yes ? "Sim" : "Não";
            if (code == "nl") return yes ? "Ja" : "Nee";
            if (code == "pl") return yes ? "Tak" : "Nie";
            if (code == "ru") return yes ? "Да" : "Нет";
            if (code == "uk") return yes ? "Так" : "Ні";
            if (code == "sv") return yes ? "Ja" : "Nej";
            if (code == "da") return yes ? "Ja" : "Nej";
            if (code == "nb") return yes ? "Ja" : "Nei";
            if (code == "fi") return yes ? "Kyllä" : "Ei";
            if (code == "cs") return yes ? "Ano" : "Ne";
            if (code == "ro") return yes ? "Da" : "Nu";
            if (code == "hu") return yes ? "Igen" : "Nem";
            if (code == "tr") return yes ? "Evet" : "Hayır";
            if (code == "el") return yes ? "Ναι" : "Όχι";
            if (code == "ja") return yes ? "はい" : "いいえ";
            if (code == "ko") return yes ? "예" : "아니요";
            if (code == "zh" || code == "zh-TW") return yes ? "是" : "否";
            if (code == "ar") return yes ? "نعم" : "لا";
            return yes ? "Yes" : "No";
        }
    }

    internal static class ChoiceDialog
    {
        public static int Show(string title, string message, string[] buttons, bool rtl, int accept, int cancel)
        {
            bool ignored;
            return ShowCore(title, message, buttons, null, out ignored, accept, cancel, false);
        }

        public static int ShowInk(string title, string message, string[] buttons, bool rtl, int accept, int cancel)
        {
            bool ignored;
            return ShowCore(title, message, buttons, null, out ignored, accept, cancel, true);
        }

        public static int ShowChecked(string title, string message, string[] buttons, string checkText, out bool applyAll, int accept, int cancel)
        {
            return ShowCore(title, message, buttons, checkText, out applyAll, accept, cancel, false);
        }

        static int[] RowWidths(string[] labels, int gap, int minW, int cap)
        {
            int n = labels == null ? 0 : labels.Length;
            int[] bw = new int[n];
            if (n == 0) return bw;
            int gaps = n > 1 ? gap * (n - 1) : 0;
            int sum = gaps;
            using (Font font = AppFont.Medium(10.5f))
            {
                for (int i = 0; i < n; i++)
                {
                    string label = labels[i] ?? "";
                    Size s = TextRenderer.MeasureText(label, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    bw[i] = Math.Max(minW, s.Width + 40);
                    sum += bw[i];
                }
            }
            if (sum > cap)
            {
                int avail = cap - gaps;
                if (avail < minW * n) avail = minW * n;
                int raw = sum - gaps;
                if (raw < 1) raw = 1;
                int used = 0;
                for (int i = 0; i < n; i++)
                {
                    int w = (int)((long)bw[i] * avail / raw);
                    if (w < minW) w = minW;
                    bw[i] = w;
                    used += w;
                }
                int over = used - avail;
                while (over > 0)
                {
                    int widest = 0;
                    for (int i = 1; i < n; i++)
                    {
                        if (bw[i] > bw[widest]) widest = i;
                    }
                    if (bw[widest] <= minW) break;
                    bw[widest]--;
                    over--;
                }
            }
            return bw;
        }

        static int ShowCore(string title, string message, string[] buttons, string checkText, out bool applyAll, int accept, int cancel, bool ink)
        {
            applyAll = false;
            using (ChromeForm form = new ChromeForm())
            {
                form.Text = title;
                form.StartPosition = FormStartPosition.CenterScreen;
                form.ShowInTaskbar = true;
                form.TopMost = true;
                AppImages.Apply(form);
                if (ink)
                {
                    form.BackColor = InstallDraw.Ink;
                    form.ForeColor = Color.White;
                }
                if (Lang.Current() == "ar")
                {
                    form.RightToLeft = RightToLeft.Yes;
                    form.RightToLeftLayout = true;
                }
                int pad = 18;
                int gap = 10;
                int inner = 460;
                int[] bw = null;
                if (ink)
                {
                    bw = RowWidths(buttons, gap, 120, 860);
                    int sum = 0;
                    for (int i = 0; i < bw.Length; i++) sum += bw[i];
                    if (bw.Length > 1) sum += gap * (bw.Length - 1);
                    inner = Math.Max(inner, sum);
                    int extra = inner - sum;
                    if (extra > 0 && bw.Length > 0)
                    {
                        int each = extra / bw.Length;
                        int rem = extra - each * bw.Length;
                        for (int i = 0; i < bw.Length; i++)
                        {
                            bw[i] += each;
                            if (i < rem) bw[i]++;
                        }
                    }
                }
                Label msg = new Label();
                msg.Text = message;
                msg.AutoSize = false;
                msg.Width = inner;
                msg.Font = AppFont.Regular(11f);
                if (ink)
                {
                    msg.ForeColor = Color.White;
                    msg.BackColor = InstallDraw.Ink;
                }
                else
                {
                    msg.ForeColor = InstallDraw.Ink;
                    msg.BackColor = InstallDraw.Cream;
                }
                Size measured = TextRenderer.MeasureText(message, msg.Font, new Size(inner, 0), TextFormatFlags.WordBreak);
                msg.Height = Math.Max(measured.Height + 4, 32);
                msg.Location = new Point(pad, 64);
                form.Controls.Add(msg);

                CheckBox box = null;
                int y = 64 + msg.Height + (ink ? 18 : 14);
                if (!string.IsNullOrEmpty(checkText))
                {
                    box = new CheckBox();
                    box.Font = AppFont.Regular(11f);
                    box.ForeColor = ink ? Color.White : InstallDraw.Ink;
                    box.BackColor = ink ? InstallDraw.Ink : InstallDraw.Cream;
                    box.Text = checkText;
                    box.AutoSize = true;
                    box.Location = new Point(pad, y);
                    box.MaximumSize = new Size(inner, 0);
                    form.Controls.Add(box);
                    y += box.Height + 12;
                }

                int result = cancel;
                Button[] made = new Button[buttons.Length];
                int x = pad;
                int buttonH = ink ? 48 : 34;
                for (int i = 0; i < buttons.Length; i++)
                {
                    InstallButton b = new InstallButton();
                    b.Font = AppFont.Medium(10.5f);
                    b.Text = buttons[i];
                    if (i == accept) b.Primary = true;
                    b.Height = buttonH;
                    if (ink)
                    {
                        b.Width = bw[i];
                        b.Location = new Point(x, y);
                        x += bw[i] + gap;
                    }
                    else
                    {
                        b.Width = inner;
                        b.Location = new Point(pad, y);
                        y += 40;
                    }
                    b.Tag = i;
                    int index = i;
                    b.Click += delegate { result = index; form.DialogResult = DialogResult.OK; form.Close(); };
                    form.Controls.Add(b);
                    made[i] = b;
                }
                if (ink) y += buttonH;
                if (accept >= 0 && accept < made.Length) form.AcceptButton = made[accept];
                if (cancel >= 0 && cancel < made.Length) form.CancelButton = made[cancel];
                form.ClientSize = new Size(inner + pad * 2, y + (ink ? 22 : 16));
                InstallCaption bar = InstallCaption.Mount(form, false, true);
                if (ink)
                {
                    bar.Font = AppFont.Medium(13.5f);
                    bar.TitleDrop = 0.5f;
                }
                form.ShowDialog();
                if (box != null) applyAll = box.Checked;
                return result;
            }
        }
    }

    internal sealed class ProgressForm : ChromeForm
    {
        Label label;
        public ProgressForm()
        {
            Text = Lang.T("installTitle");
            StartPosition = FormStartPosition.CenterScreen;
            ControlBox = false;
            TopMost = true;
            ShowInTaskbar = true;
            AppImages.Apply(this);
            if (Lang.Current() == "ar")
            {
                RightToLeft = RightToLeft.Yes;
                RightToLeftLayout = true;
            }
            ClientSize = new Size(460, 112);
            label = new Label();
            label.Font = AppFont.Regular(11f);
            label.BackColor = InstallDraw.Cream;
            label.ForeColor = InstallDraw.Ink;
            label.AutoSize = false;
            label.Bounds = new Rectangle(18, 62, 424, 36);
            Controls.Add(label);
            InstallCaption.Mount(this, false, false);
        }

        public void Update(int index, int total, string name)
        {
            label.Text = index.ToString(CultureInfo.CurrentCulture) + " / " + total.ToString(CultureInfo.CurrentCulture) + "  " + name;
        }
    }

    internal static class Worker
    {
        public static int RunList(string listPath)
        {
            string[] lines = null;
            try
            {
                lines = File.ReadAllLines(listPath, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                AppDialog.Show(null, ex.Message, Lang.T("errorTitle"), MessageBoxButtons.OK);
                return 1;
            }
            finally
            {
                try { File.Delete(listPath); }
                catch { }
            }
            if (lines.Length == 0 || string.IsNullOrEmpty(lines[0])) return 1;
            List<string> files = new List<string>();
            for (int i = 1; i < lines.Length; i++) files.Add(lines[i]);
            MoveResult result = Mover.Run(lines[0], files, new DialogPrompt());
            ShowSummary(result);
            return result.Error == null ? 0 : 1;
        }

        public static void ShowSummary(MoveResult result)
        {
            if (result == null) return;
            if (result.Cancelled && result.Moved == 0 && result.NotMoved.Count == 0 && string.IsNullOrEmpty(result.Error))
                return;
            if (!string.IsNullOrEmpty(result.Error) && result.Moved == 0)
            {
                AppDialog.Show(null, result.Error, Lang.T("errorTitle"), MessageBoxButtons.OK);
                return;
            }
            if (result.NotMoved.Count == 0 && string.IsNullOrEmpty(result.Error)) return;
            string dest = result.Destination == null ? "" : result.Destination;
            int failed = result.NotMoved.Count;
            if (failed == 0) failed = 1;
            string body = Lang.F("partialText", result.Moved, dest, failed);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(body);
            sb.AppendLine();
            if (!string.IsNullOrEmpty(result.Error)) sb.AppendLine(result.Error);
            sb.AppendLine(Lang.T("failList"));
            int max = Math.Min(8, result.NotMoved.Count);
            for (int i = 0; i < max; i++) sb.AppendLine(result.NotMoved[i]);
            if (result.NotMoved.Count > max) sb.AppendLine("...");
            AppDialog.Show(null, sb.ToString(), Lang.T("doneTitle"), MessageBoxButtons.OK);
        }
    }

    [ComVisible(true)]
    [Guid("B7E4C2A1-9D58-4F63-8A70-1C5E6D3F2B90")]
    [ClassInterface(ClassInterfaceType.None)]
    public sealed class ShellExtension : IShellExtInit, IContextMenu
    {
        List<string> files = new List<string>();
        string anchor;

        public int Initialize(IntPtr pidlFolder, IntPtr pdtobj, IntPtr hkeyProgID)
        {
            try
            {
                files = ReadDataObject(pdtobj);
                anchor = FirstFile(files);
                return 0;
            }
            catch
            {
                files = new List<string>();
                anchor = null;
                return unchecked((int)0x80004005);
            }
        }

        internal void LoadForTest(string[] paths)
        {
            files = new List<string>();
            if (paths != null)
            {
                for (int i = 0; i < paths.Length; i++) files.Add(paths[i]);
            }
            anchor = FirstFile(files);
        }

        // The filesystem view puts the focused item first. A right-click focuses that file,
        // so the menu name follows the file under the pointer, not the first file in the view.
        static string FirstFile(List<string> list)
        {
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++)
            {
                string p = list[i];
                if (string.IsNullOrEmpty(p)) continue;
                try
                {
                    if (Directory.Exists(p)) continue;
                }
                catch
                {
                }
                return p;
            }
            return null;
        }

        public int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags)
        {
            try
            {
                const uint CMF_DEFAULTONLY = 0x00000001;
                if ((uFlags & CMF_DEFAULTONLY) != 0) return 0;
                if (string.IsNullOrEmpty(anchor)) return 0;
                if (idCmdFirst > idCmdLast) return 0;
                string caption = Names.MenuCaption(Names.FolderNameFromFile(anchor));
                bool ok = Native.InsertMenu(hmenu, indexMenu, Native.MF_BYPOSITION | Native.MF_STRING, (UIntPtr)idCmdFirst, caption);
                if (!ok) return unchecked((int)0x80004005);
                try
                {
                    IntPtr bitmap = AppImages.MenuBitmap();
                    if (bitmap != IntPtr.Zero)
                    {
                        Native.MENUITEMINFO info = new Native.MENUITEMINFO();
                        info.cbSize = (uint)Marshal.SizeOf(typeof(Native.MENUITEMINFO));
                        info.fMask = Native.MIIM_BITMAP;
                        info.hbmpItem = bitmap;
                        Native.SetMenuItemInfo(hmenu, idCmdFirst, false, ref info);
                    }
                }
                catch
                {
                }
                return 1;
            }
            catch
            {
                return unchecked((int)0x80004005);
            }
        }

        public int InvokeCommand(IntPtr pici)
        {
            try
            {
                if (pici == IntPtr.Zero || string.IsNullOrEmpty(anchor)) return unchecked((int)0x80070057);
                if (!VerbMatches(pici)) return unchecked((int)0x80070057);
                string listPath = Path.Combine(Path.GetTempPath(), "mtnf-" + Guid.NewGuid().ToString("N") + ".txt");
                List<string> lines = new List<string>();
                lines.Add(anchor);
                for (int i = 0; i < files.Count; i++) lines.Add(files[i]);
                File.WriteAllLines(listPath, lines.ToArray(), new UTF8Encoding(true));
                string exe = WorkerExe();
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                {
                    Native.MessageBox(IntPtr.Zero, exe, Lang.T("errorTitle"), 0x10);
                    return unchecked((int)0x80004005);
                }
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exe;
                psi.Arguments = "--run \"" + listPath + "\"";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                Process.Start(psi);
                return 0;
            }
            catch (Exception ex)
            {
                try { Native.MessageBox(IntPtr.Zero, ex.Message, Lang.T("errorTitle"), 0x10); }
                catch { }
                return unchecked((int)0x80004005);
            }
        }

        static string WorkerExe()
        {
            string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string exact = Path.Combine(dir, "Folderize.exe");
            if (File.Exists(exact)) return exact;
            string[] found = Directory.GetFiles(dir, "Folderize*.exe");
            string best = null;
            DateTime bestTime = DateTime.MinValue;
            for (int i = 0; i < found.Length; i++)
            {
                DateTime t = File.GetLastWriteTimeUtc(found[i]);
                if (best == null || t > bestTime)
                {
                    best = found[i];
                    bestTime = t;
                }
            }
            return best;
        }

        static bool VerbMatches(IntPtr pici)
        {
            int cb = Marshal.ReadInt32(pici);
            int verbOffset = 8 + IntPtr.Size;
            if (cb < verbOffset + IntPtr.Size) return false;
            IntPtr lpVerb = Marshal.ReadIntPtr(pici, verbOffset);
            long v = lpVerb.ToInt64();
            if (v >= 0 && v <= 0xFFFF) return v == 0;
            string ansi = Marshal.PtrToStringAnsi(lpVerb);
            if (ansi != null && ansi.Equals("movetonamedfolder", StringComparison.OrdinalIgnoreCase)) return true;
            int wideOffset = 16 + IntPtr.Size * 5;
            if (cb >= wideOffset + IntPtr.Size)
            {
                IntPtr wide = Marshal.ReadIntPtr(pici, wideOffset);
                if (wide != IntPtr.Zero)
                {
                    string s = Marshal.PtrToStringUni(wide);
                    if (s != null && s.Equals("movetonamedfolder", StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            return false;
        }

        public int GetCommandString(UIntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax)
        {
            try
            {
                if (idCmd != UIntPtr.Zero) return unchecked((int)0x80070057);
                if (pszName == IntPtr.Zero || cchMax == 0) return 0;
                uint kind = uType & 0x0000000F;
                string text;
                if (kind == 0x00000004 || kind == 0x00000000) text = "movetonamedfolder";
                else if (kind == 0x00000005 || kind == 0x00000001) text = Lang.T("help");
                else return unchecked((int)0x80004001);
                bool unicode = (uType & 0x00000004) != 0 || kind == 0x00000004 || kind == 0x00000005;
                if (unicode)
                {
                    byte[] data = Encoding.Unicode.GetBytes(text + "\0");
                    if (data.Length > (int)cchMax * 2) return unchecked((int)0x8007007A);
                    Marshal.Copy(data, 0, pszName, data.Length);
                }
                else
                {
                    byte[] data = Encoding.Default.GetBytes(text + "\0");
                    if (data.Length > (int)cchMax) return unchecked((int)0x8007007A);
                    Marshal.Copy(data, 0, pszName, data.Length);
                }
                return 0;
            }
            catch
            {
                return unchecked((int)0x80004005);
            }
        }

        static List<string> ReadDataObject(IntPtr pDataObj)
        {
            List<string> list = new List<string>();
            if (pDataObj == IntPtr.Zero) return list;
            System.Runtime.InteropServices.ComTypes.IDataObject data = (System.Runtime.InteropServices.ComTypes.IDataObject)Marshal.GetObjectForIUnknown(pDataObj);
            FORMATETC fmt = new FORMATETC();
            fmt.cfFormat = 15;
            fmt.ptd = IntPtr.Zero;
            fmt.dwAspect = DVASPECT.DVASPECT_CONTENT;
            fmt.lindex = -1;
            fmt.tymed = TYMED.TYMED_HGLOBAL;
            STGMEDIUM med = new STGMEDIUM();
            data.GetData(ref fmt, out med);
            try
            {
                if (med.unionmember != IntPtr.Zero)
                    list = ReadHdrop(med.unionmember);
            }
            finally
            {
                try { Native.ReleaseStgMedium(ref med); }
                catch { }
            }
            return list;
        }

        internal static List<string> ReadHdrop(IntPtr hdrop)
        {
            List<string> list = new List<string>();
            uint count = Native.DragQueryFile(hdrop, 0xFFFFFFFF, null, 0);
            for (uint i = 0; i < count; i++)
            {
                uint len = Native.DragQueryFile(hdrop, i, null, 0);
                StringBuilder sb = new StringBuilder((int)len + 1);
                Native.DragQueryFile(hdrop, i, sb, sb.Capacity);
                if (sb.Length > 0) list.Add(sb.ToString());
            }
            return list;
        }
    }

    internal static class AppImages
    {
        static Icon group;
        static IntPtr menuBitmap;
        static int menuSize;

        public static string Home()
        {
            return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        }

        public static Icon Group()
        {
            if (group != null) return group;
            try
            {
                string path = Path.Combine(Home(), "icon.ico");
                if (!File.Exists(path)) return null;
                group = new Icon(path);
            }
            catch
            {
                group = null;
            }
            return group;
        }

        public static void Apply(Form form)
        {
            try
            {
                Icon source = Group();
                if (form == null || source == null) return;
                form.ShowIcon = true;
                form.Icon = (Icon)source.Clone();
            }
            catch
            {
            }
        }

        public static IntPtr MenuBitmap()
        {
            try
            {
                int size = Native.GetSystemMetrics(49);
                if (size < 16) size = 16;
                if (size > 64) size = 64;
                if (menuBitmap != IntPtr.Zero && menuSize == size) return menuBitmap;
                string ico = Path.Combine(Home(), "icon.ico");
                IntPtr created = IntPtr.Zero;
                if (File.Exists(ico)) created = MakeMenuBitmapFromIcon(ico, size);
                if (created == IntPtr.Zero)
                {
                    string png = Path.Combine(Home(), "icon.png");
                    if (!File.Exists(png)) return IntPtr.Zero;
                    created = MakeMenuBitmap(png, size);
                }
                if (created == IntPtr.Zero) return IntPtr.Zero;
                if (menuBitmap != IntPtr.Zero) Native.DeleteObject(menuBitmap);
                menuBitmap = created;
                menuSize = size;
                return menuBitmap;
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        static IntPtr MakeMenuBitmapFromIcon(string path, int size)
        {
            using (Icon ico = new Icon(path, size, size))
            using (Bitmap src = ico.ToBitmap())
            using (Bitmap scaled = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(scaled))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.DrawImage(src, new Rectangle(0, 0, size, size));
                }
                return PremultipliedDib(scaled);
            }
        }

        static IntPtr MakeMenuBitmap(string path, int size)
        {
            using (Bitmap src = new Bitmap(path))
            using (Bitmap scaled = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(scaled))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.DrawImage(src, new Rectangle(0, 0, size, size));
                }
                return PremultipliedDib(scaled);
            }
        }

        static IntPtr PremultipliedDib(Bitmap bmp)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            Native.BITMAPINFOHEADER header = new Native.BITMAPINFOHEADER();
            header.biSize = 40;
            header.biWidth = w;
            header.biHeight = -h;
            header.biPlanes = 1;
            header.biBitCount = 32;
            header.biCompression = 0;
            IntPtr bits;
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            IntPtr dib = Native.CreateDIBSection(screen, ref header, 0, out bits, IntPtr.Zero, 0);
            Native.ReleaseDC(IntPtr.Zero, screen);
            if (dib == IntPtr.Zero || bits == IntPtr.Zero) return IntPtr.Zero;
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] row = new byte[w * 4];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (y * data.Stride)), row, 0, w * 4);
                    for (int x = 0; x < w; x++)
                    {
                        int i = x * 4;
                        byte b = row[i];
                        byte gch = row[i + 1];
                        byte r = row[i + 2];
                        byte a = row[i + 3];
                        row[i] = (byte)(b * a / 255);
                        row[i + 1] = (byte)(gch * a / 255);
                        row[i + 2] = (byte)(r * a / 255);
                        row[i + 3] = a;
                    }
                    Marshal.Copy(row, 0, new IntPtr(bits.ToInt64() + (y * w * 4)), w * 4);
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            return dib;
        }
    }

    internal static class Native
    {
        public const uint MF_BYPOSITION = 0x00000400;
        public const uint MF_STRING = 0x00000000;
        public const uint MF_BYCOMMAND = 0x00000000;
        public const uint MIIM_BITMAP = 0x00000080;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MENUITEMINFO
        {
            public uint cbSize;
            public uint fMask;
            public uint fType;
            public uint fState;
            public uint wID;
            public IntPtr hSubMenu;
            public IntPtr hbmpChecked;
            public IntPtr hbmpUnchecked;
            public IntPtr dwItemData;
            public IntPtr dwTypeData;
            public uint cch;
            public IntPtr hbmpItem;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "InsertMenuW")]
        public static extern bool InsertMenu(IntPtr hMenu, uint uPosition, uint uFlags, UIntPtr uIDNewItem, string lpNewItem);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "SetMenuItemInfoW")]
        public static extern bool SetMenuItemInfo(IntPtr hmenu, uint item, bool byPosition, ref MENUITEMINFO lpmii);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMenuStringW")]
        public static extern int GetMenuString(IntPtr hMenu, uint uIDItem, StringBuilder lpString, int cchMax, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll")]
        public static extern bool DestroyMenu(IntPtr hMenu);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
        public static extern int MessageBox(IntPtr hWnd, string text, string caption, uint type);

        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern uint DragQueryFile(IntPtr hDrop, uint iFile, StringBuilder lpszFile, int cch);

        [DllImport("ole32.dll")]
        public static extern void ReleaseStgMedium(ref STGMEDIUM pmedium);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GlobalLock(IntPtr hMem);

        [DllImport("kernel32.dll")]
        public static extern bool GlobalUnlock(IntPtr hMem);

        [DllImport("shell32.dll")]
        public static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        public const uint GMEM_MOVEABLE = 0x0002;
        public const uint GMEM_ZEROINIT = 0x0040;

        public static IntPtr BuildHdrop(string[] paths)
        {
            int chars = 1;
            for (int i = 0; i < paths.Length; i++) chars += paths[i].Length + 1;
            int header = 20;
            int bytes = header + chars * 2;
            IntPtr h = GlobalAlloc(GMEM_MOVEABLE | GMEM_ZEROINIT, (UIntPtr)bytes);
            IntPtr p = GlobalLock(h);
            try
            {
                Marshal.WriteInt32(p, 0, header);
                Marshal.WriteInt32(p, 16, 1);
                int offset = header;
                for (int i = 0; i < paths.Length; i++)
                {
                    byte[] raw = Encoding.Unicode.GetBytes(paths[i] + "\0");
                    Marshal.Copy(raw, 0, new IntPtr(p.ToInt64() + offset), raw.Length);
                    offset += raw.Length;
                }
            }
            finally
            {
                GlobalUnlock(h);
            }
            return h;
        }
    }

    internal static class Installer
    {
        public const string Clsid = "{B7E4C2A1-9D58-4F63-8A70-1C5E6D3F2B90}";

        public static string InstallDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Folderize"); }
        }

        public static string InstalledDll()
        {
            string saved = SavedDll(@"Software\Folderize");
            if (!string.IsNullOrEmpty(saved)) return saved;
            saved = SavedDll(@"Software\MoveToNamedFolder");
            if (!string.IsNullOrEmpty(saved)) return saved;
            return Path.Combine(InstallDir, "Folderize.dll");
        }

        static string SavedDll(string keyPath)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(keyPath))
                {
                    if (k == null) return null;
                    string saved = k.GetValue("Dll") as string;
                    if (!string.IsNullOrEmpty(saved) && File.Exists(saved)) return saved;
                }
            }
            catch { }
            return null;
        }

        public static bool IsInstalled()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\*\shellex\ContextMenuHandlers\Folderize"))
            {
                if (k == null) return false;
                string v = k.GetValue("") as string;
                return string.Equals(v, Clsid, StringComparison.OrdinalIgnoreCase);
            }
        }

        public static void Install(string dllPath)
        {
            if (string.IsNullOrEmpty(dllPath) || !File.Exists(dllPath))
                throw new FileNotFoundException("dll", dllPath);
            AssemblyName dllName = AssemblyName.GetAssemblyName(dllPath);
            string asm = dllName.FullName;
            string version = dllName.Version.ToString();
            string codeBase = new Uri(dllPath).AbsoluteUri;
            string className = "Folderize.ShellExtension";
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\CLSID\" + Clsid, false); }
            catch { }
            using (RegistryKey cls = Registry.CurrentUser.CreateSubKey(@"Software\Classes\CLSID\" + Clsid))
            {
                cls.SetValue("", "Folderize");
                using (RegistryKey inproc = cls.CreateSubKey("InprocServer32"))
                {
                    inproc.SetValue("", "mscoree.dll");
                    inproc.SetValue("ThreadingModel", "Apartment");
                    inproc.SetValue("Class", className);
                    inproc.SetValue("Assembly", asm);
                    inproc.SetValue("RuntimeVersion", "v4.0.30319");
                    inproc.SetValue("CodeBase", codeBase);
                    using (RegistryKey ver = inproc.CreateSubKey(version))
                    {
                        ver.SetValue("Class", className);
                        ver.SetValue("Assembly", asm);
                        ver.SetValue("RuntimeVersion", "v4.0.30319");
                        ver.SetValue("CodeBase", codeBase);
                    }
                }
            }
            using (RegistryKey handler = Registry.CurrentUser.CreateSubKey(@"Software\Classes\*\shellex\ContextMenuHandlers\Folderize"))
            {
                handler.SetValue("", Clsid);
            }
            using (RegistryKey approved = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved"))
            {
                approved.SetValue(Clsid, "Folderize");
            }
            string exe = Assembly.GetExecutingAssembly().Location;
            if (string.IsNullOrEmpty(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(exe))
                exe = Path.Combine(Path.GetDirectoryName(dllPath), "Folderize.exe");
            using (RegistryKey uninstall = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Folderize"))
            {
                uninstall.SetValue("DisplayName", Lang.T("installTitle"));
                uninstall.SetValue("UninstallString", "\"" + exe + "\" --uninstall");
                uninstall.SetValue("Publisher", "Folderize");
                uninstall.SetValue("NoModify", 1, RegistryValueKind.DWord);
                uninstall.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            WriteShortcut(exe, dllPath);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Folderize"))
            {
                k.SetValue("Dll", dllPath);
                k.SetValue("Exe", exe);
                k.SetValue("Language", "auto");
            }
            RemoveLegacy();
            Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        static void RemoveLegacy()
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\*\shellex\ContextMenuHandlers\MoveToNamedFolder", false); }
            catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\MoveToNamedFolder", false); }
            catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\MoveToNamedFolder", false); }
            catch { }
        }

        public static void Uninstall()
        {
            RemoveLegacy();
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\*\shellex\ContextMenuHandlers\Folderize", false); }
            catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\CLSID\" + Clsid, false); }
            catch { }
            try
            {
                using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved", true))
                {
                    if (approved != null) approved.DeleteValue(Clsid, false);
                }
            }
            catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Folderize", false); }
            catch { }
            RemoveShortcut();
            Native.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }

        static string ShortcutPath()
        {
            string dir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            return Path.Combine(dir, Lang.T("installTitle") + ".lnk");
        }

        static void RemoveShortcut()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Folderize"))
                {
                    if (k != null)
                    {
                        string old = k.GetValue("Shortcut") as string;
                        if (!string.IsNullOrEmpty(old) && File.Exists(old)) File.Delete(old);
                    }
                }
            }
            catch { }
            try
            {
                string[] langs = new string[Lang.Choices.Length];
                for (int i = 0; i < Lang.Choices.Length; i++) langs[i] = Lang.Choices[i][0];
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                for (int i = 0; i < langs.Length; i++)
                {
                    string p = Path.Combine(dir, Lang.T(langs[i], "installTitle") + ".lnk");
                    if (File.Exists(p)) File.Delete(p);
                }
            }
            catch { }
        }

        static void WriteShortcut(string exe, string dllPath)
        {
            try
            {
                RemoveShortcut();
                string path = ShortcutPath();
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(shellType);
                object lnk = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
                Type t = lnk.GetType();
                t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { exe });
                t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { Path.GetDirectoryName(exe) });
                t.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { Lang.T("installTitle") });
                t.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { exe + ",0" });
                t.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Folderize"))
                {
                    k.SetValue("Shortcut", path);
                    k.SetValue("Dll", dllPath);
                    k.SetValue("Exe", exe);
                }
            }
            catch
            {
            }
        }
    }

    internal static class InstallDraw
    {
        public static readonly Color Ink = Color.FromArgb(28, 20, 14);
        public static readonly Color Cream = Color.FromArgb(247, 241, 232);
        public static readonly Color Amber = Color.FromArgb(232, 137, 12);
        public static readonly Color AmberDark = Color.FromArgb(196, 106, 8);
        public static readonly Color Muted = Color.FromArgb(110, 91, 72);
        public static readonly Color Line = Color.FromArgb(226, 210, 188);
        public static readonly Color Edge = Color.FromArgb(140, 112, 84);
        public static readonly Color CloseHot = Color.FromArgb(184, 48, 38);

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d < 2 || r.Width < 2 || r.Height < 2)
            {
                path.AddRectangle(r);
                return path;
            }
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d < 2f || r.Width < 2f || r.Height < 2f)
            {
                path.AddRectangle(r);
                return path;
            }
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            path.StartFigure();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class InstallButton : Button
    {
        public bool Primary;
        bool hot;

        public InstallButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = InstallDraw.Cream;
            ForeColor = InstallDraw.Ink;
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hot = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hot = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (Parent != null) BackColor = Parent.BackColor;
        }

        Color PageColor()
        {
            if (Parent != null) return Parent.BackColor;
            return BackColor;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(PageColor()))
                e.Graphics.FillRectangle(b, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(PageColor());
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Color fill = Primary
                ? (hot ? InstallDraw.AmberDark : InstallDraw.Amber)
                : (hot ? Color.FromArgb(255, 232, 206) : Color.White);
            Color edge = Primary
                ? (hot ? Color.FromArgb(150, 78, 4) : Color.FromArgb(184, 102, 6))
                : InstallDraw.Line;
            float margin = 1f;
            float stroke = 1f;
            RectangleF box = new RectangleF(margin, margin, Width - margin * 2f - stroke, Height - margin * 2f - stroke);
            using (GraphicsPath path = InstallDraw.Round(box, 7f))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(edge, stroke))
            {
                pen.LineJoin = LineJoin.Round;
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
            Rectangle textBox = new Rectangle(0, -1, Width, Height);
            TextRenderer.DrawText(g, Text, Font, textBox, InstallDraw.Ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    internal sealed class InstallCaption : Control
    {
        Rectangle minBox;
        Rectangle closeBox;
        int hot;
        int down;
        public bool ShowMinimize = true;
        public bool ShowClose = true;
        public float TitleDrop;

        public InstallCaption()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            DoubleBuffered = true;
        }

        public static InstallCaption Mount(Form form, bool minimize, bool close)
        {
            InstallCaption bar = new InstallCaption();
            bar.ShowMinimize = minimize;
            bar.ShowClose = close;
            bar.Text = form.Text;
            bar.Font = AppFont.SemiBold(13f);
            bar.RightToLeft = form.RightToLeft;
            bar.Height = 48;
            form.Controls.Add(bar);
            bar.FitWidth();
            return bar;
        }

        public void FitWidth()
        {
            Form form = FindForm();
            if (form == null) return;
            SetBounds(0, 0, form.ClientSize.Width, 48);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(InstallDraw.Ink);
            bool rtl = RightToLeft == RightToLeft.Yes;
            int side = Math.Max(26, Height - 20);
            int gap = 6;
            int edge = 12;
            int y = (Height - side) / 2;
            closeBox = Rectangle.Empty;
            minBox = Rectangle.Empty;
            if (!rtl)
            {
                int x = Width - edge;
                if (ShowClose)
                {
                    x -= side;
                    closeBox = new Rectangle(x, y, side, side);
                    x -= gap;
                }
                if (ShowMinimize)
                {
                    x -= side;
                    minBox = new Rectangle(x, y, side, side);
                }
            }
            else
            {
                int x = edge;
                if (ShowClose)
                {
                    closeBox = new Rectangle(x, y, side, side);
                    x += side + gap;
                }
                if (ShowMinimize) minBox = new Rectangle(x, y, side, side);
            }
            if (ShowMinimize) PaintBox(e.Graphics, minBox, false, hot == 1);
            if (ShowClose) PaintBox(e.Graphics, closeBox, true, hot == 2);
            int iconSize = Math.Min(22, Height - 22);
            int iconX = rtl ? Width - edge - iconSize : edge;
            Icon icon = AppImages.Group();
            if (icon != null)
                e.Graphics.DrawIcon(icon, new Rectangle(iconX, (Height - iconSize) / 2 - 1, iconSize, iconSize));
            int textLeft = iconX + iconSize + 10;
            int textRight = Width - edge;
            if (!rtl)
            {
                if (ShowMinimize && !minBox.IsEmpty) textRight = minBox.X - 10;
                else if (ShowClose && !closeBox.IsEmpty) textRight = closeBox.X - 10;
            }
            else
            {
                textRight = iconX - 10;
                textLeft = edge;
                if (ShowClose && !closeBox.IsEmpty) textLeft = closeBox.Right + 12;
                if (ShowMinimize && !minBox.IsEmpty) textLeft = minBox.Right + 12;
            }
            int textW = textRight - textLeft;
            if (textW < 20) textW = 20;
            AppFont.DrawTitle(e.Graphics, Text, Font, new Rectangle(textLeft, 0, textW, Height), Color.White, rtl, -TitleDrop);
            using (SolidBrush accent = new SolidBrush(InstallDraw.Amber))
                e.Graphics.FillRectangle(accent, 0, Height - 3, Width, 3);
        }

        static void PaintBox(Graphics g, Rectangle r, bool close, bool over)
        {
            Color fill = over
                ? (close ? InstallDraw.CloseHot : Color.FromArgb(42, 255, 255, 255))
                : Color.FromArgb(28, 255, 255, 255);
            using (SolidBrush b = new SolidBrush(fill))
            using (GraphicsPath path = InstallDraw.Round(r, 6))
                g.FillPath(b, path);
            AppFont.DrawIcon(g, close ? "\uf00d" : "\uf068", 11f, r, Color.White);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int next = 0;
            if (ShowClose && closeBox.Contains(e.Location)) next = 2;
            else if (ShowMinimize && minBox.Contains(e.Location)) next = 1;
            if (next != hot)
            {
                hot = next;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hot = 0;
            down = 0;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (ShowMinimize && minBox.Contains(e.Location)) down = 1;
                else if (ShowClose && closeBox.Contains(e.Location)) down = 2;
                else
                {
                    Form form = FindForm();
                    if (form != null)
                    {
                        Native.ReleaseCapture();
                        Native.SendMessage(form.Handle, 0xA1, new IntPtr(2), IntPtr.Zero);
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            Form form = FindForm();
            if (form != null && e.Button == MouseButtons.Left)
            {
                if (down == 1 && ShowMinimize && minBox.Contains(e.Location)) form.WindowState = FormWindowState.Minimized;
                else if (down == 2 && ShowClose && closeBox.Contains(e.Location)) form.Close();
            }
            down = 0;
            base.OnMouseUp(e);
        }
    }

    internal sealed class InstallForm : Form
    {
        InstallCaption caption;
        Label[] lines;
        InstallButton reinstall;
        InstallButton uninstall;
        InstallButton closeButton;
        string dllPath;
        bool justInstalled;

        public InstallForm(string dll, bool installedNow)
        {
            dllPath = dll;
            justInstalled = installedNow;
            Font = AppFont.Regular(11f);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            BackColor = InstallDraw.Ink;
            ForeColor = Color.White;
            DoubleBuffered = true;
            AppImages.Apply(this);

            caption = new InstallCaption();
            caption.Font = AppFont.Medium(13.5f);
            lines = new Label[12];
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = new Label();
                lines[i].Font = AppFont.Regular(11f);
                lines[i].ForeColor = Color.White;
                lines[i].BackColor = InstallDraw.Ink;
                Controls.Add(lines[i]);
            }
            reinstall = new InstallButton();
            reinstall.Font = AppFont.Medium(10.5f);
            reinstall.Click += OnReinstall;
            uninstall = new InstallButton();
            uninstall.Font = AppFont.Medium(10.5f);
            uninstall.Click += OnUninstall;
            closeButton = new InstallButton();
            closeButton.Font = AppFont.Medium(10.5f);
            closeButton.Primary = true;
            closeButton.DialogResult = DialogResult.OK;
            closeButton.Click += delegate { Close(); };
            Controls.Add(reinstall);
            Controls.Add(uninstall);
            Controls.Add(closeButton);
            Controls.Add(caption);
            AcceptButton = closeButton;
            CancelButton = closeButton;
            ApplyText();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Size desired = LayoutForm();
            ChromeForm.LockClient(this, desired);
            ActiveControl = closeButton;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;
                cp.Style |= 0x00020000;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int pref = 2;
                Native.DwmSetWindowAttribute(Handle, 33, ref pref, 4);
            }
            catch
            {
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(InstallDraw.Ink))
                e.Graphics.FillRectangle(b, ClientRectangle);
        }

        void ApplyText()
        {
            bool ar = Lang.Current() == "ar";
            RightToLeft = ar ? RightToLeft.Yes : RightToLeft.No;
            RightToLeftLayout = false;
            Text = Lang.T("installTitle");
            caption.Text = Text;
            caption.RightToLeft = RightToLeft;
            ShowLines(justInstalled ? Lang.T("installed") : Lang.T("installText"));
            reinstall.Text = Lang.T("install");
            uninstall.Text = Lang.T("uninstall");
            closeButton.Text = Lang.T("close");
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i].RightToLeft = RightToLeft;
                lines[i].TextAlign = ar ? ContentAlignment.TopRight : ContentAlignment.TopLeft;
            }
            LayoutForm();
        }

        int usedLines;

        void ShowLines(string text)
        {
            string raw = text == null ? "" : text.Replace("\r", "");
            string[] parts = raw.Split('\n');
            int count = 0;
            for (int i = 0; i < parts.Length && count < lines.Length; i++)
            {
                lines[count].Text = parts[i];
                lines[count].Visible = parts[i].Length > 0;
                count++;
            }
            usedLines = count;
            for (int i = count; i < lines.Length; i++)
            {
                lines[i].Text = "";
                lines[i].Visible = false;
            }
        }

        Size LayoutForm()
        {
            int pad = 28;
            int widest = 460;
            for (int i = 0; i < lines.Length; i++)
            {
                if (!lines[i].Visible) continue;
                widest = Math.Max(widest, FitWidth(SingleWidth(lines[i].Text, lines[i].Font)));
            }
            int gap = 10;
            int bh = Math.Max(36, Font.Height + 18);
            int b1 = ButtonWidth(reinstall);
            int b2 = ButtonWidth(uninstall);
            int b3 = ButtonWidth(closeButton);
            widest = Math.Max(widest, b1 + b2 + b3 + gap * 2);
            int clientW = widest + pad * 2;
            int bar = Math.Max(52, Font.Height + 30);
            caption.Dock = DockStyle.Top;
            caption.Height = bar;
            bool ar = RightToLeft == RightToLeft.Yes;
            int y = bar + 22;
            for (int i = 0; i < usedLines; i++)
            {
                if (!lines[i].Visible)
                {
                    y += 12;
                    continue;
                }
                int h = Measure(lines[i].Text, lines[i].Font, widest);
                lines[i].SetBounds(pad, y, widest, h);
                y += h + 4;
            }
            y += 22;
            if (!ar)
            {
                int x = pad + widest - b3;
                closeButton.SetBounds(x, y, b3, bh);
                x -= gap + b2;
                uninstall.SetBounds(x, y, b2, bh);
                x -= gap + b1;
                reinstall.SetBounds(x, y, b1, bh);
            }
            else
            {
                int x = pad;
                closeButton.SetBounds(x, y, b3, bh);
                x += b3 + gap;
                uninstall.SetBounds(x, y, b2, bh);
                x += b2 + gap;
                reinstall.SetBounds(x, y, b1, bh);
            }
            y += bh + 24;
            Size desired = new Size(clientW, y);
            ClientSize = desired;
            caption.Invalidate();
            return desired;
        }

        static int FitWidth(int width)
        {
            if (width > 680) return 680;
            return width;
        }

        static int SingleWidth(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            Size s = TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            return s.Width + 28;
        }

        static int ButtonWidth(Button button)
        {
            Size s = TextRenderer.MeasureText(button.Text, button.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            return Math.Max(118, s.Width + 32);
        }

        static int Measure(string text, Font font, int width)
        {
            Size s = TextRenderer.MeasureText(text, font, new Size(width, 0), TextFormatFlags.WordBreak);
            return Math.Max(s.Height + 2, font.Height);
        }

        void OnReinstall(object sender, EventArgs e)
        {
            try
            {
                string dll = dllPath;
                if (string.IsNullOrEmpty(dll) || !File.Exists(dll))
                    dll = Installer.InstalledDll();
                Installer.Install(dll);
                justInstalled = true;
                ApplyText();
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, ex.Message, Lang.T("errorTitle"), MessageBoxButtons.OK);
            }
        }

        void OnUninstall(object sender, EventArgs e)
        {
            DialogResult answer = AppDialog.Show(this, Lang.T("uninstallAsk"), Lang.T("installTitle"), MessageBoxButtons.YesNo);
            if (answer != DialogResult.Yes) return;
            Installer.Uninstall();
            justInstalled = false;
            AppDialog.Show(this, Lang.T("uninstalled"), Lang.T("installTitle"), MessageBoxButtons.OK);
            Close();
        }
    }

    internal static class SelfTest
    {
        static int failures;

        static void Expect(bool cond, string msg)
        {
            if (cond) return;
            failures++;
            Console.WriteLine("FAIL: " + msg);
        }

        public static int Run()
        {
            failures = 0;
            Expect(Lang.Problems.Count == 0, "lang problems " + string.Join(", ", Lang.Problems.ToArray()));
            Expect(Lang.Choices.Length >= 20, "language count");
            Expect(Lang.Has("fr") && Lang.Has("en") && Lang.Has("ar") && Lang.Has("ja") && Lang.Has("zh-TW") && Lang.Has("pt-BR"), "missing language");
            Expect(Lang.Format("fr", "menu", "Photo") == "Déplacer vers le dossier \"Photo\"", "french menu");
            Expect(Lang.T("fr", "installTitle") == "Folderize", "app name");
            Expect(Lang.T("fr", "installed") == "L'installation est terminée!\n\nPour utiliser Folderize :\n\n1. Sélectionnez un ou plusieurs fichiers dans l'explorateur.\n2. Cliquez avec le bouton droit de la souris sur l'un des fichiers sélectionnés.\n3. Cliquez sur la commande de Folderize dans le menu contextuel.\n\nSi les commandes de Folderize n'apparaissent pas dans le menu contextuel, fermez l'explorateur de fichiers, puis relancez-le.", "installed lines");
            Expect(Lang.T("fr", "changeLangHint") == "Choisissez la langue d'affichage des options de Folderize dans le menu contextuel.", "lang hint");
            for (int i = 0; i < Lang.Choices.Length; i++)
            {
                string code = Lang.Choices[i][0];
                Expect(Lang.Has(code), "has " + code);
                string menu = Lang.T(code, "menu");
                string block = Lang.T(code, "blockText");
                string partial = Lang.T(code, "partialText");
                string done = Lang.T(code, "doneText");
                string create = Lang.T(code, "create");
                Expect(menu.IndexOf("{0}") >= 0, code + " menu placeholder");
                Expect(Lang.T(code, "installed").IndexOf('\n') >= 0, code + " installed lines");
                Expect(Lang.T(code, "changeLangHint").IndexOf("Folderize") >= 0, code + " hint");
                Expect(create.IndexOf("{0}") >= 0, code + " create placeholder");
                Expect(block.IndexOf("{0}") >= 0 && block.IndexOf("{1}") >= 0, code + " block placeholders");
                Expect(done.IndexOf("{0}") >= 0 && done.IndexOf("{1}") >= 0, code + " done placeholders");
                Expect(partial.IndexOf("{0}") >= 0 && partial.IndexOf("{1}") >= 0 && partial.IndexOf("{2}") >= 0, code + " partial placeholders");
                string formatted = Lang.Format(code, "partialText", 1, "X", 2);
                Expect(formatted.IndexOf("{0}") < 0, code + " format failed");
            }
            Expect(Lang.MapCulture("fr-CA") == "fr", "fr-CA");
            Expect(Lang.MapCulture("en-US") == "en", "en-US");
            Expect(Lang.MapCulture("de-AT") == "de", "de-AT");
            Expect(Lang.MapCulture("pt-BR") == "pt-BR", "pt-BR");
            Expect(Lang.MapCulture("pt-PT") == "pt", "pt-PT");
            Expect(Lang.MapCulture("zh-TW") == "zh-TW", "zh-TW");
            Expect(Lang.MapCulture("zh-CN") == "zh", "zh-CN");
            Expect(Lang.MapCulture("nb-NO") == "nb", "nb");
            Expect(Lang.MapCulture("xx-YY") == "en", "fallback");
            Expect(Names.FolderNameFromFile(@"C:\a\Rapport final.txt") == "Rapport final", "stem");
            Expect(Names.FolderNameFromFile(@"C:\a\file.tar.gz") == "file.tar", "multi ext");
            Expect(Names.FolderNameFromFile(@"C:\a\.gitignore") == ".gitignore", "dotfile");
            Expect(Names.FolderNameFromFile(@"C:\a\readme") == "readme", "no ext");
            Expect(Names.FolderNameFromFile(@"C:\a\CON.txt") == "CON (1)", "reserved");
            Expect(Names.FolderNameFromFile(@"C:\a\été.txt") == "été", "unicode");
            string caption = Names.MenuCaption("A & B");
            Expect(caption.IndexOf("A && B") >= 0, "ampersand " + caption);

            string root = Path.Combine(Path.GetTempPath(), "mtnf-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                TestSimple(root);
                TestSeveral(root);
                TestNoExtension(root);
                TestAdd(root);
                TestCreateNumbered(root);
                TestNumberTaken(root);
                TestConflictKeep(root);
                TestConflictReplace(root);
                TestConflictSkip(root);
                TestCancel(root);
                TestOtherDirectory(root);
                TestUnicode(root);
                TestReadOnly(root);
                TestSkipDirectory(root);
                TestDotfile(root);
                TestMenuOrder(root);
                TestHdrop(root);
            }
            finally
            {
                try { Directory.Delete(root, true); }
                catch { }
            }

            Expect(AppImages.Group() != null, "window icon");
            Expect(AppImages.MenuBitmap() != IntPtr.Zero, "menu icon");

            if (failures == 0)
            {
                Console.WriteLine("PASS");
                return 0;
            }
            Console.WriteLine("FAIL " + failures.ToString(CultureInfo.InvariantCulture));
            return 1;
        }

        static void Write(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content, Encoding.UTF8);
        }

        static void TestSimple(string root)
        {
            string dir = Path.Combine(root, "simple");
            string src = Path.Combine(dir, "Photo vacances.txt");
            Write(src, "bonjour");
            MoveResult r = Mover.Run(src, new string[] { src }, new ScriptPrompt());
            string dest = Path.Combine(dir, "Photo vacances", "Photo vacances.txt");
            Expect(r.Moved == 1, "simple moved");
            Expect(!File.Exists(src), "simple source gone");
            Expect(File.Exists(dest), "simple dest");
            Expect(File.ReadAllText(dest, Encoding.UTF8) == "bonjour", "simple content");
        }

        static void TestSeveral(string root)
        {
            string dir = Path.Combine(root, "several");
            string a = Path.Combine(dir, "Alpha.txt");
            string b = Path.Combine(dir, "Beta.txt");
            string c = Path.Combine(dir, "Gamma.txt");
            Write(a, "A");
            Write(b, "B");
            Write(c, "C");
            MoveResult r = Mover.Run(b, new string[] { a, b, c }, new ScriptPrompt());
            Expect(r.Moved == 3, "several count");
            Expect(Directory.Exists(Path.Combine(dir, "Beta")), "several folder name is the clicked file");
            Expect(!Directory.Exists(Path.Combine(dir, "Alpha")), "several did not use the other name");
            Expect(!File.Exists(a) && !File.Exists(b) && !File.Exists(c), "several sources gone");
            Expect(File.ReadAllText(Path.Combine(dir, "Beta", "Alpha.txt"), Encoding.UTF8) == "A", "several A");
            Expect(File.ReadAllText(Path.Combine(dir, "Beta", "Beta.txt"), Encoding.UTF8) == "B", "several B");
        }

        static void TestNoExtension(string root)
        {
            string dir = Path.Combine(root, "noext");
            string src = Path.Combine(dir, "readme");
            Write(src, "notes");
            MoveResult r = Mover.Run(src, new string[] { src }, new ScriptPrompt());
            string dest = Path.Combine(dir, "readme", "readme");
            Expect(r.Moved == 1, "noext moved " + r.Error);
            Expect(Directory.Exists(Path.Combine(dir, "readme")), "noext folder");
            Expect(File.Exists(dest), "noext file inside");
            Expect(File.ReadAllText(dest, Encoding.UTF8) == "notes", "noext content");
            Expect(Directory.GetFiles(dir).Length == 0, "noext nothing left beside the folder");
        }

        static void TestAdd(string root)
        {
            string dir = Path.Combine(root, "add");
            string folder = Path.Combine(dir, "photo");
            Directory.CreateDirectory(folder);
            Write(Path.Combine(folder, "keep.txt"), "keep");
            string src = Path.Combine(dir, "photo.jpg");
            Write(src, "img");
            ScriptPrompt prompt = new ScriptPrompt();
            prompt.OnFolder = FolderChoice.Add;
            MoveResult r = Mover.Run(src, new string[] { src }, prompt);
            Expect(r.Moved == 1, "add moved");
            Expect(!File.Exists(src), "add source gone");
            Expect(File.Exists(Path.Combine(folder, "photo.jpg")), "add inside");
            Expect(File.ReadAllText(Path.Combine(folder, "keep.txt"), Encoding.UTF8) == "keep", "add kept old");
            Expect(!Directory.Exists(Path.Combine(dir, "photo (1)")), "add did not create (1)");
        }

        static void TestCreateNumbered(string root)
        {
            string dir = Path.Combine(root, "num");
            Directory.CreateDirectory(Path.Combine(dir, "photo"));
            Write(Path.Combine(dir, "photo", "old.txt"), "old");
            string a = Path.Combine(dir, "photo.jpg");
            string b = Path.Combine(dir, "autre.png");
            Write(a, "A");
            Write(b, "B");
            ScriptPrompt prompt = new ScriptPrompt();
            prompt.OnFolder = FolderChoice.CreateNew;
            MoveResult r = Mover.Run(a, new string[] { a, b }, prompt);
            Expect(r.Moved == 2, "num moved");
            Expect(File.Exists(Path.Combine(dir, "photo (1)", "photo.jpg")), "num jpg");
            Expect(File.Exists(Path.Combine(dir, "photo (1)", "autre.png")), "num png");
            Expect(!File.Exists(a) && !File.Exists(b), "num sources gone");
            Expect(File.Exists(Path.Combine(dir, "photo", "old.txt")), "num old folder untouched");
        }

        static void TestNumberTaken(string root)
        {
            string dir = Path.Combine(root, "num2");
            Directory.CreateDirectory(Path.Combine(dir, "photo"));
            Directory.CreateDirectory(Path.Combine(dir, "photo (1)"));
            string src = Path.Combine(dir, "photo.jpg");
            Write(src, "Z");
            ScriptPrompt prompt = new ScriptPrompt();
            prompt.OnFolder = FolderChoice.CreateNew;
            MoveResult r = Mover.Run(src, new string[] { src }, prompt);
            Expect(File.Exists(Path.Combine(dir, "photo (2)", "photo.jpg")), "uses (2) " + r.Destination);
            Expect(!File.Exists(src), "num2 source gone");
        }

        static void TestConflictKeep(string root)
        {
            string dir = Path.Combine(root, "keep");
            string folder = Path.Combine(dir, "notes");
            Directory.CreateDirectory(folder);
            Write(Path.Combine(folder, "notes.txt"), "old");
            string src = Path.Combine(dir, "notes.txt");
            Write(src, "new");
            ScriptPrompt prompt = new ScriptPrompt();
            prompt.OnFolder = FolderChoice.Add;
            prompt.OnConflict = ConflictChoice.KeepBoth;
            MoveResult r = Mover.Run(src, new string[] { src }, prompt);
            Expect(r.Moved == 1, "keep moved");
            Expect(File.ReadAllText(Path.Combine(folder, "notes.txt"), Encoding.UTF8) == "old", "keep original");
            Expect(File.ReadAllText(Path.Combine(folder, "notes (1).txt"), Encoding.UTF8) == "new", "keep renamed");
            Expect(!File.Exists(src), "keep source gone");
        }

        static void TestConflictReplace(string root)
        {
            string dir = Path.Combine(root, "replace");
            string folder = Path.Combine(dir, "notes");
            Directory.CreateDirectory(folder);
            Write(Path.Combine(folder, "notes.txt"), "old");
            string src = Path.Combine(dir, "notes.txt");
            Write(src, "new");
            ScriptPrompt prompt = new ScriptPrompt();
            prompt.OnFolder = FolderChoice.Add;
            prompt.OnConflict = ConflictChoice.Replace;
            Mover.Run(src, new string[] { src }, prompt);
            Expect(File.ReadAllText(Path.Combine(folder, "notes.txt"), Encoding.UTF8) == "new", "replace content");
            Expect(!File.Exists(Path.Combine(folder, "notes (1).txt")), "replace no extra");
            Expect(!File.Exists(src), "replace source gone");
        }

        static void TestConflictSkip(string root)
        {
            string dir = Path.Combine(root, "skip");
            string folder = Path.Combine(dir, "notes");
            Directory.CreateDirectory(folder);
            Write(Path.Combine(folder, "notes.txt"), "old");
            string src = Path.Combine(dir, "notes.txt");
            Write(src, "new");
            ScriptPrompt prompt = new ScriptPrompt();
            prompt.OnFolder = FolderChoice.Add;
            prompt.OnConflict = ConflictChoice.Skip;
            MoveResult r = Mover.Run(src, new string[] { src }, prompt);
            Expect(r.Skipped == 1, "skip counted");
            Expect(File.Exists(src), "skip source stays");
            Expect(File.ReadAllText(Path.Combine(folder, "notes.txt"), Encoding.UTF8) == "old", "skip dest stays");
        }

        static void TestCancel(string root)
        {
            string dir = Path.Combine(root, "cancel");
            Directory.CreateDirectory(Path.Combine(dir, "photo"));
            string src = Path.Combine(dir, "photo.jpg");
            Write(src, "stay");
            ScriptPrompt prompt = new ScriptPrompt();
            prompt.OnFolder = FolderChoice.Cancel;
            MoveResult r = Mover.Run(src, new string[] { src }, prompt);
            Expect(r.Cancelled, "cancel flag");
            Expect(r.Moved == 0, "cancel moved none");
            Expect(File.Exists(src), "cancel source stays");
            Expect(File.ReadAllText(src, Encoding.UTF8) == "stay", "cancel content");
        }

        static void TestOtherDirectory(string root)
        {
            string dir = Path.Combine(root, "cross");
            string sub = Path.Combine(dir, "ailleurs");
            string anchor = Path.Combine(dir, "Cible.txt");
            string other = Path.Combine(sub, "loin.txt");
            Write(anchor, "ici");
            Write(other, "la");
            MoveResult r = Mover.Run(anchor, new string[] { anchor, other }, new ScriptPrompt());
            Expect(r.Moved == 2, "cross moved");
            Expect(File.Exists(Path.Combine(dir, "Cible", "loin.txt")), "cross brought the other file");
            Expect(!File.Exists(other), "cross other source gone");
            Expect(!File.Exists(anchor), "cross anchor gone");
        }

        static void TestUnicode(string root)
        {
            string dir = Path.Combine(root, "uni");
            string src = Path.Combine(dir, "été.txt");
            Write(src, "soleil");
            Mover.Run(src, new string[] { src }, new ScriptPrompt());
            string dest = Path.Combine(dir, "été", "été.txt");
            Expect(File.Exists(dest), "unicode dest");
            Expect(!File.Exists(src), "unicode source gone");
            Expect(File.ReadAllText(dest, Encoding.UTF8) == "soleil", "unicode content");
        }

        static void TestReadOnly(string root)
        {
            string dir = Path.Combine(root, "ro");
            string src = Path.Combine(dir, "verrou.txt");
            Write(src, "lock");
            File.SetAttributes(src, FileAttributes.ReadOnly);
            Mover.Run(src, new string[] { src }, new ScriptPrompt());
            string dest = Path.Combine(dir, "verrou", "verrou.txt");
            Expect(File.Exists(dest), "ro dest");
            Expect(!File.Exists(src), "ro source gone");
            Expect((File.GetAttributes(dest) & FileAttributes.ReadOnly) != 0, "ro kept");
            File.SetAttributes(dest, FileAttributes.Normal);
        }

        static void TestSkipDirectory(string root)
        {
            string dir = Path.Combine(root, "dirs");
            string src = Path.Combine(dir, "seul.txt");
            Write(src, "x");
            Directory.CreateDirectory(Path.Combine(dir, "un-dossier"));
            MoveResult r = Mover.Run(src, new string[] { src, Path.Combine(dir, "un-dossier") }, new ScriptPrompt());
            Expect(r.Moved == 1, "dir skipped");
            Expect(Directory.Exists(Path.Combine(dir, "un-dossier")), "dir left in place");
        }

        static void TestDotfile(string root)
        {
            string dir = Path.Combine(root, "dot");
            string src = Path.Combine(dir, ".gitignore");
            Write(src, "*");
            Mover.Run(src, new string[] { src }, new ScriptPrompt());
            Expect(File.Exists(Path.Combine(dir, ".gitignore", ".gitignore")), "dotfile inside");
            Expect(!File.Exists(src), "dotfile source is now the folder, file itself is inside");
        }

        static void TestMenuOrder(string root)
        {
            string dir = Path.Combine(root, "menu");
            Directory.CreateDirectory(dir);
            string first = Path.Combine(dir, "ZZ premier.txt");
            string clicked = Path.Combine(dir, "AA clique.txt");
            ShellExtension ext = new ShellExtension();
            ext.LoadForTest(new string[] { clicked, first });
            IntPtr menu = Native.CreatePopupMenu();
            try
            {
                int hr = ext.QueryContextMenu(menu, 0, 100, 200, 0);
                Expect(hr == 1, "menu hr");
                StringBuilder sb = new StringBuilder(300);
                Native.GetMenuString(menu, 100, sb, sb.Capacity, Native.MF_BYCOMMAND);
                Expect(sb.ToString().IndexOf("AA clique") >= 0, "menu uses clicked file: " + sb.ToString());
                Expect(sb.ToString().IndexOf("ZZ premier") < 0, "menu ignores the other file");
            }
            finally
            {
                Native.DestroyMenu(menu);
            }
        }

        static void TestHdrop(string root)
        {
            string a = Path.Combine(root, "h", "clique.txt");
            string b = Path.Combine(root, "h", "autre.txt");
            IntPtr h = Native.BuildHdrop(new string[] { a, b });
            try
            {
                List<string> list = ShellExtension.ReadHdrop(h);
                Expect(list.Count == 2, "hdrop count");
                Expect(list[0] == a, "hdrop first is clicked");
                Expect(list[1] == b, "hdrop second");
            }
            finally
            {
                // GlobalAlloc memory is freed by the process. A test leak of one block is acceptable.
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                if (Has(args, "--selftest"))
                    return SelfTest.Run();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (Has(args, "--run"))
                {
                    string list = ArgValue(args, "--run");
                    if (string.IsNullOrEmpty(list) && args.Length >= 2) list = args[1];
                    return Worker.RunList(list);
                }
                if (Has(args, "--uninstall"))
                {
                    if (Has(args, "--quiet"))
                    {
                        Installer.Uninstall();
                        return 0;
                    }
                    DialogResult answer = AppDialog.Show(null, Lang.T("uninstallAsk"), Lang.T("installTitle"), MessageBoxButtons.YesNo);
                    if (answer == DialogResult.Yes)
                    {
                        Installer.Uninstall();
                        AppDialog.Show(null, Lang.T("uninstalled"), Lang.T("installTitle"), MessageBoxButtons.OK);
                    }
                    return 0;
                }
                string dll = ArgValue(args, "--dll");
                if (string.IsNullOrEmpty(dll))
                    dll = Installer.InstalledDll();
                bool doInstall = Has(args, "--install");
                if (doInstall)
                    Installer.Install(dll);
                if (Has(args, "--quiet"))
                    return 0;
                Application.Run(new InstallForm(dll, doInstall));
                return 0;
            }
            catch (Exception ex)
            {
                try
                {
                    AppDialog.Show(null, ex.Message, "Folderize", MessageBoxButtons.OK);
                }
                catch
                {
                    Console.Error.WriteLine(ex.ToString());
                }
                return 1;
            }
        }

        static bool Has(string[] args, string name)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static string ArgValue(string[] args, string name)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    return args[i + 1];
            }
            return null;
        }
    }
}
