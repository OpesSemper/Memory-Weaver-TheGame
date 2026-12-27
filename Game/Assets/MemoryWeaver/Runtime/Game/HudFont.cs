using System.Collections;
using System.Text;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.UIElements;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// The font of all text on screen: one with Thai that ships with Windows 10 and 11, read from the player's
    /// own computer, so no font data goes into the repository or the game.
    /// </summary>
    public static class HudFont
    {
        const int WarmUpFrames = 3;

        static FontAsset _font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _font = null;
            JobsUtility.ResetJobWorkerCount();
        }

        /// <summary>
        /// Sets the font, and hides the content until the font holds every letter. Unity 6000.7 adds letters to
        /// a new font from worker threads, and on a slow first start that can leave text garbled, partly missing
        /// or blank for the whole session. So one label adds them all while no worker threads run.
        /// </summary>
        public static IEnumerator Apply(VisualElement screen, VisualElement content)
        {
            if (_font)
            {
                screen.style.unityFontDefinition = FontDefinition.FromSDFFont(_font);
                yield break;
            }
            _font = FontAsset.CreateFontAsset("Leelawadee UI", "Regular", 90) ?? FontAsset.CreateFontAsset("Tahoma", "Regular", 90);
            screen.style.unityFontDefinition = FontDefinition.FromSDFFont(_font);
            content.style.display = DisplayStyle.None;
            JobsUtility.JobWorkerCount = 0;
            var label = new Label(Letters()) { enableRichText = false, pickingMode = PickingMode.Ignore };
            label.AddToClassList("warm-up");
            screen.Add(label);
            for (int i = 0; i < WarmUpFrames; i++) yield return null;
            label.RemoveFromHierarchy();
            content.style.display = DisplayStyle.Flex;
            JobsUtility.ResetJobWorkerCount();
        }

        static string Letters()
        {
            var letters = new StringBuilder("“”‘’…–—•·×฿ฯๆะาเแโใไฤฦ ");
            for (char c = '!'; c <= '~'; c++) letters.Append(c);
            for (char c = 'ก'; c <= 'ฮ'; c++) letters.Append(c).Append(' ').Append(c).Append("ุ ");
            for (char c = '๐'; c <= '๙'; c++) letters.Append(c);
            // Marks change shape with what they sit on: a plain letter, a tall one, and a vowel.
            foreach (char letter in "กป")
                foreach (string vowel in new[] { "", "ิ", "ี", "ึ", "ื", "ั", "็", "ํ", "ู", "ฺ" })
                    foreach (string tone in new[] { "", "่", "้", "๊", "๋", "์" })
                        letters.Append(' ').Append(letter).Append(vowel).Append(tone);
            return letters.Append(" ก่ำ ก้ำ ป่ำ ป้ำ").ToString();
        }
    }
}
