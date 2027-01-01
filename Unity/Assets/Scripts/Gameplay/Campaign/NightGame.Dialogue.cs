using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightCafe
{
    public sealed partial class NightGame
    {
        private enum DialogueCue
        {
            Day1Start, Day1WrongPour, Day1Resolved,
            Day2Start, Day2TurningRestricted, Day2DryCloth, Day2Resolved,
            Day3Start, Day3OverwrittenRule, Day3ChairStacked, Day3WarehouseEntry, Day3ChalkStopped,
            Day4Start, Day4Leak, Day4SpraySuccess, Day4Notebook, Day4TrapSet, Day4Captured,
            Day5Start, Day5ClockStopped, Day5Identity, Day5OriginalFootage, Day5RecordCorrection, Day5Threshold
        }

        [Serializable]
        private sealed class DialogueFile
        {
            public DialogueLine[] lines = Array.Empty<DialogueLine>();
        }

        [Serializable]
        private struct DialogueLine
        {
            public string cue, text;
        }

        private readonly Dictionary<DialogueCue, string> dialogueLines = new();
        private readonly HashSet<DialogueCue> deliveredDialogue = new();
        private string activeSubtitle;
        private float subtitleRemaining;

        private void BeginDialogue()
        {
            foreach (var line in JsonUtility.FromJson<DialogueFile>(view.dialogue.text).lines)
                if (Enum.TryParse(line.cue, out DialogueCue cue) && !string.IsNullOrWhiteSpace(line.text))
                    dialogueLines[cue] = line.text;

            Speak(Day switch
            {
                1 => DialogueCue.Day1Start,
                2 => DialogueCue.Day2Start,
                3 => DialogueCue.Day3Start,
                4 => DialogueCue.Day4Start,
                _ => DialogueCue.Day5Start
            });
        }

        private void Speak(DialogueCue cue, bool repeat = false)
        {
            if (!dialogueLines.TryGetValue(cue, out string text) || (!repeat && !deliveredDialogue.Add(cue))) return;
            activeSubtitle = text;
            subtitleRemaining = Mathf.Clamp(2 + text.Length / 13f, 4, 8);
        }

        private void RefreshDialogue()
        {
            bool visible = !paused && !InventoryOpen && subtitleRemaining > 0;
            view.ShowSubtitle(visible ? activeSubtitle : null, storyBusy || overlay != Overlay.None);
            if (visible) subtitleRemaining -= Time.deltaTime;
        }
    }
}
