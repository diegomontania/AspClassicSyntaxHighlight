using System;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Outlining;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Diagnostics
{
    // Sonda temporária: 8s após a view do .asp abrir, despeja no diag log TODAS
    // as regiões que o outlining manager aceitou (GetAllRegions). A diferença
    // entre o que o tagger yielda e o que o manager segura mostra quais regiões
    // foram rejeitadas — e se há regiões de outra fonte (outlining nativo do
    // WebForms) sobrepondo as nossas. Remove após diagnóstico.
    [Export(typeof(IWpfTextViewCreationListener))]
    [ContentType("any")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    internal sealed class OutliningProbe : IWpfTextViewCreationListener
    {
        private readonly IOutliningManagerService _outliningService;

        [ImportingConstructor]
        internal OutliningProbe(IOutliningManagerService outliningService)
        {
            _outliningService = outliningService;
        }

        public void TextViewCreated(IWpfTextView textView)
        {
            try
            {
                var path = GetDocumentPath(textView);
                if (path == null || !path.EndsWith(".asp", StringComparison.OrdinalIgnoreCase)) return;
                var view = textView;
                Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(4000);
                        var log = Path.Combine(Path.GetTempPath(), "AspClassicDiag.log");
                        var manager = _outliningService.GetOutliningManager(view);
                        File.AppendAllText(log, $"{DateTime.Now:O} probe: manager={(manager == null ? "NULL" : "ok")} enabled={(manager != null && manager.Enabled)} viewBuffer={view.TextBuffer.ContentType.TypeName}{Environment.NewLine}");
                        if (manager == null) return;
                        manager.RegionsChanged += async (s, e) =>
                        {
                            var log2 = Path.Combine(Path.GetTempPath(), "AspClassicDiag.log");
                            try
                            {
                                var now = manager.GetAllRegions(new SnapshotSpan(view.TextSnapshot, 0, view.TextSnapshot.Length)).Count();
                                File.AppendAllText(log2,
                                    $"{DateTime.Now:O} probe RegionsChanged: enabled={manager.Enabled} countNow={now} snapshotVer={view.TextSnapshot.Version.VersionNumber}{Environment.NewLine}");
                                await Task.Delay(3000);
                                var later = manager.GetAllRegions(new SnapshotSpan(view.TextSnapshot, 0, view.TextSnapshot.Length)).Count();
                                File.AppendAllText(log2,
                                    $"{DateTime.Now:O} probe RegionsChanged+3s: count={later} enabled={manager.Enabled} snapshotVer={view.TextSnapshot.Version.VersionNumber}{Environment.NewLine}");
                            }
                            catch
                            {
                                // diagnóstico nunca pode quebrar o editor
                            }
                        };
                        manager.RegionsExpanded += (s, e) => LogCount(manager, view, "RegionsExpanded");
                        manager.RegionsCollapsed += (s, e) => LogCount(manager, view, "RegionsCollapsed");
                        for (int delay = 8000; delay <= 30000; delay += 8000)
                        {
                            await Task.Delay(delay == 8000 ? 4000 : 8000);
                            LogCount(manager, view, $"t+{delay}ms");
                        }
                        await DumpRegions(manager, view);
                    }
                    catch (Exception ex)
                    {
                        try
                        {
                            File.AppendAllText(Path.Combine(Path.GetTempPath(), "AspClassicDiag.log"),
                                $"{DateTime.Now:O} probe failed: {ex.GetType().Name}: {ex.Message}{Environment.NewLine}");
                        }
                        catch
                        {
                            // diagnóstico nunca pode quebrar o editor
                        }
                    }
                });
            }
            catch
            {
                // diagnóstico nunca pode quebrar o editor
            }
        }

        private static void LogCount(IOutliningManager manager, IWpfTextView view, string tag)
        {
            try
            {
                var snapshot = view.TextSnapshot;
                var count = manager.GetAllRegions(new SnapshotSpan(snapshot, 0, snapshot.Length)).Count();
                File.AppendAllText(Path.Combine(Path.GetTempPath(), "AspClassicDiag.log"),
                    $"{DateTime.Now:O} probe {tag}: regions={count}{Environment.NewLine}");
            }
            catch
            {
                // diagnóstico nunca pode quebrar o editor
            }
        }

        private static async Task DumpRegions(IOutliningManager manager, IWpfTextView view)
        {
            try
            {
                var snapshot = view.TextSnapshot;
                var log = Path.Combine(Path.GetTempPath(), "AspClassicDiag.log");
                var exposed = manager.GetAllRegions(new SnapshotSpan(snapshot, 0, snapshot.Length), exposedRegionsOnly: true).ToList();
                File.AppendAllText(log, $"{DateTime.Now:O} probe DUMP exposed={exposed.Count}:{Environment.NewLine}");
                foreach (var r in exposed)
                {
                    var edit = ((ITrackingSpan)r.Extent).TextBuffer.CurrentSnapshot;
                    var s = r.Extent.GetSpan(edit);
                    var hint = r.CollapsedForm as string ?? "(null)";
                    if (hint.Length > 40) hint = hint.Substring(0, 37) + "...";
                    var sStart = s.Start.Position;
                    var startLine = sStart >= edit.Length ? 0 : edit.GetLineFromPosition(sStart).LineNumber + 1;
                    File.AppendAllText(log,
                        $"{DateTime.Now:O}   exposed line {startLine} start {sStart} isCollapsed={r.IsCollapsed} hint={hint}{Environment.NewLine}");
                }
            }
            catch (Exception ex)
            {
                try
                {
                    File.AppendAllText(Path.Combine(Path.GetTempPath(), "AspClassicDiag.log"),
                        $"{DateTime.Now:O} probe DUMP failed: {ex.GetType().Name}: {ex.Message}{Environment.NewLine}");
                }
                catch
                {
                    // diagnóstico nunca pode quebrar o editor
                }
            }
        }

        private static string GetDocumentPath(IWpfTextView textView)
        {
            foreach (var buffer in textView.BufferGraph.GetTextBuffers(_ => true))
            {
                if (buffer.Properties.TryGetProperty(typeof(ITextDocument), out ITextDocument doc) && doc.FilePath != null)
                    return doc.FilePath;
            }
            return null;
        }
    }
}
