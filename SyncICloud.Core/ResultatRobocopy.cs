namespace SyncICloud.Core;

public static class ResultatRobocopy
{
    public static string Niveau(int code) => code < 0 || code >= 8 ? "ERREUR"
        : (code & 4) != 0 ? "AVERTISSEMENT" : "INFO";
    public static bool Reussi(int code) => code >= 0 && code < 8;
}
