using System.Windows;
using SWSquadronsDLSS.Core;

namespace SWSquadronsDLSS;

public partial class App : Application
{
   protected override void OnStartup(StartupEventArgs e)
   {
      Updater.CleanupOldExe(); // leftover of a self-update
      base.OnStartup(e);
   }
}
