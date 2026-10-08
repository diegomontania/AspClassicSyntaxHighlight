using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Shell;

namespace AspClassic.Vsix
{
    // Pacote mínimo: garante o load da assembly no CLR do VS (host in-proc é
    // .NET Framework) e o registro do binding path para descoberta MEF.
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [Guid(AspClassicPackage.PackageGuidString)]
    [ProvideBindingPath]
    public sealed class AspClassicPackage : AsyncPackage
    {
        public const string PackageGuidString = "8F3C2B6A-1D4E-4A7B-9C5E-3F6A2B8D1E47";

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await base.InitializeAsync(cancellationToken, progress);
            try
            {
                File.AppendAllText(Path.Combine(Path.GetTempPath(), "AspClassicDiag.log"),
                    $"{DateTime.Now:O} AspClassicPackage.InitializeAsync OK{Environment.NewLine}");
            }
            catch
            {
                // diagnóstico nunca pode quebrar o editor
            }
        }
    }
}
