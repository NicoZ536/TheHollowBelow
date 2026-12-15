namespace HollowBelow.Contracts
{
    /// <summary>
    /// Version of the cross-session contract surface. Bumped by lead-architecture for every change
    /// (MINOR: additive, MAJOR: breaking). History: docs/ARCHITECTURE.md §9 "Contract changelog".
    /// Rules: only lead-architecture edits this assembly; changes are requested via an "interface-change" issue.
    /// Allowed UnityEngine types in contracts: Vector3, Quaternion, Transform (reference only).
    /// </summary>
    public static class ContractsInfo
    {
        public const string Version = "0.5.0";
    }
}
