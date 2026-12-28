using UnityEditor;
using UnityEngine;

namespace MemoryWeaver.EditorTools
{
    /// <summary>Tests and builds that run without a window stay silent too, so they can run while someone works at the computer.</summary>
    [InitializeOnLoad]
    static class QuietBatchMode
    {
        static QuietBatchMode()
        {
            if (Application.isBatchMode) EditorUtility.audioMasterMute = true;
        }
    }
}
