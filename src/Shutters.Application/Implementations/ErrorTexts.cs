using Shutters.Domain.Model;

namespace Shutters.Application.Implementations
{
    public class ErrorTexts : IErrorTexts
    {
        public string? Find(Language language, ErrorCode code, string name)
        {
            switch (language)
            {
                case Language.French:
                    return GetFrench(code, name);
                case Language.English:
                    return GetEnglish(code, name);
                default:
                    return null;
            }
        }

        public string? FindBlocked(Language language, ShutterBlockedEventArgs blocked)
        {
            string name = blocked.Shutter.Name;
            string stoppedAt = blocked.StoppedAt.Percent.ToString();
            string target = blocked.Target.Percent.ToString();

            switch (language)
            {
                case Language.French:
                    return blocked.HasMoved
                        ? name + " est à " + stoppedAt + " % au lieu de " + target + " %. "
                            + "Si personne n'a arrêté ce volet, cherchez un obstacle sur son passage."
                        : name + " n'a pas bougé et reste à " + stoppedAt + " % au lieu de " + target + " %. "
                            + "Vérifiez que rien ne retient ce volet, sinon son moteur est peut-être en panne.";
                case Language.English:
                    return blocked.HasMoved
                        ? name + " is at " + stoppedAt + "% instead of " + target + "%. "
                            + "If nobody stopped this shutter, look for something in its way."
                        : name + " did not move and is still at " + stoppedAt + "% instead of " + target + "%. "
                            + "Check that nothing is holding this shutter, otherwise its motor may be faulty.";
                default:
                    return null;
            }
        }

        private static string? GetFrench(ErrorCode code, string name)
        {
            switch (code)
            {
                case ErrorCode.ShutterUnreachable:
                    return name + " ne répond pas. Vérifiez son alimentation, puis réessayez.";
                case ErrorCode.ShutterRefused:
                    return name + " a refusé l'ordre.";
                case ErrorCode.ShutterNotSupported:
                    return name + " ne sait pas exécuter cet ordre.";
                case ErrorCode.ShutterFault:
                    return name + " signale une panne.";
                case ErrorCode.NetworkUnavailable:
                    return "Le boîtier n'est pas connecté au réseau des volets.";
                case ErrorCode.ModuleUnreachable:
                    return "Le module Zigbee du boîtier ne répond pas. Redémarrez le boîtier.";
                case ErrorCode.NoShutterReachable:
                    return "Aucun volet ne répond. Débranchez puis rebranchez le boîtier. "
                        + "Si rien ne change, vérifiez l'alimentation des volets.";
                case ErrorCode.PositionUnknown:
                    return "La position de " + name + " est inconnue. Ouvrez ou fermez ce volet entièrement, puis réessayez.";
                case ErrorCode.NoFavoritePosition:
                    return name + " n'a pas de position favorite.";
                case ErrorCode.ShutterNotFound:
                    return "Ce volet n'est pas configuré.";
                case ErrorCode.GroupNotFound:
                    return "Le groupe " + name + " n'existe pas.";
                case ErrorCode.ScenarioNotFound:
                    return "Le scénario " + name + " n'existe pas.";
                case ErrorCode.Unexpected:
                    return "Une erreur inattendue s'est produite.";
                default:
                    return null;
            }
        }

        private static string? GetEnglish(ErrorCode code, string name)
        {
            switch (code)
            {
                case ErrorCode.ShutterUnreachable:
                    return name + " is not responding. Check its power, then try again.";
                case ErrorCode.ShutterRefused:
                    return name + " refused the order.";
                case ErrorCode.ShutterNotSupported:
                    return name + " cannot carry out this order.";
                case ErrorCode.ShutterFault:
                    return name + " reports a fault.";
                case ErrorCode.NetworkUnavailable:
                    return "The box is not connected to the shutter network.";
                case ErrorCode.ModuleUnreachable:
                    return "The Zigbee module of the box is not responding. Restart the box.";
                case ErrorCode.NoShutterReachable:
                    return "No shutter is responding. Unplug the box, then plug it back in. "
                        + "If nothing changes, check the power of the shutters.";
                case ErrorCode.PositionUnknown:
                    return "The position of " + name + " is unknown. Fully open or close this shutter, then try again.";
                case ErrorCode.NoFavoritePosition:
                    return name + " has no favorite position.";
                case ErrorCode.ShutterNotFound:
                    return "This shutter is not configured.";
                case ErrorCode.GroupNotFound:
                    return "The group " + name + " does not exist.";
                case ErrorCode.ScenarioNotFound:
                    return "The scenario " + name + " does not exist.";
                case ErrorCode.Unexpected:
                    return "Something unexpected went wrong.";
                default:
                    return null;
            }
        }
    }
}
