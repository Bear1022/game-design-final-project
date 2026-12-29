using UnityEngine;

namespace NeonBreach.Core
{
    /// <summary>
    /// 場景可互動對象介面（鑰匙、能源核心、急救包、隔離門、出口等）。
    /// </summary>
    public interface IInteractable
    {
        string Prompt { get; }
        bool CanInteract(GameObject actor);
        void Interact(GameObject actor);
    }
}