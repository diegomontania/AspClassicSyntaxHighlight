using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Shell;

namespace AspClassic.Vsix
{
    // Pacote mínimo: existe para o pkgdef gerado registrar o binding path da
    // pasta da extensão (resolução de AspClassic.Core.dll pelas partes MEF).
    // Sem auto-load: as partes MEF carregam sem depender do pacote.
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [System.Runtime.InteropServices.Guid(AspClassicPackage.PackageGuidString)]
    [ProvideBindingPath]
    public sealed class AspClassicPackage : AsyncPackage
    {
        public const string PackageGuidString = "8F3C2B6A-1D4E-4A7B-9C5E-3F6A2B8D1E47";

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await base.InitializeAsync(cancellationToken, progress);
        }
    }
}
