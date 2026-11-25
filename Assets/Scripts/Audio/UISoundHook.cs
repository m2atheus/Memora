using System;
using Memora.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Memora.Audio
{
    /// <summary>
    /// Click and hover sound of one button, added to every button by <see cref="MemoraAudio"/>. The sound follows the
    /// button's role, read from its name when it is used (buttons built in code are renamed after they are created):
    /// going forward ("Novo jogo", "Iniciar partida", "Jogar novamente") rings brighter, going back ("Voltar",
    /// "Cancelar", "Salvar e voltar") a step lower, the player count and difficulty play a note of the scale, and the
    /// buttons whose action has its own sound (cards, pause, character choice, withdrawal) stay quiet here.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UISoundHook : MonoBehaviour, IPointerEnterHandler
    {
        private Button button;

        /// <summary>What a button sounds like: the click (none = silent) with its transposition, and whether hovering ticks.</summary>
        public readonly struct Cue
        {
            public readonly Sfx? Click;
            public readonly float Semitones;
            public readonly bool Hover;
            public Cue(Sfx? click, float semitones = 0f, bool hover = true) { Click = click; Semitones = semitones; Hover = hover; }
        }

        private void Awake()
        {
            button = GetComponent<Button>();
            if (button != null) button.onClick.AddListener(OnClick);
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(OnClick);
        }

        private void OnClick()
        {
            Cue cue = CueFor(button);
            if (cue.Click.HasValue) MemoraAudio.Play(cue.Click.Value, cue.Semitones);
        }

        public void OnPointerEnter(PointerEventData data)
        {
            if (button != null && button.interactable && CueFor(button).Hover) MemoraAudio.Play(Sfx.UiHover);
        }

        private static readonly string[] Forward = { "NewGameButton", "ContinueButton", "ConfirmButton", "StartButton", "PlayAgainButton" };
        private static readonly string[] Backward =
        {
            "BackButton", "CancelButton", "CancelWithdrawButton", "ClosePickerButton", "ExitButton", "FinishReturnButton",
            "ReturnToMenuButton", "SaveExitButton"
        };
        private static readonly string[] Quiet =
        {
            "PauseButton", "ChallengePauseButton", "ResumeButton", "ConfirmWithdrawButton", "SoundToggleButton"
        };

        public static Cue CueFor(Button button)
        {
            if (button == null) return new Cue(null, 0f, false);
            // The memory cards turn with their own sound (and never tick on hover).
            if (button.GetComponentInParent<MemoryCardUI>(true) != null) return new Cue(null, 0f, false);
            string name = button.name;
            if (name.StartsWith("PlayerCountOption_", StringComparison.Ordinal)
                && int.TryParse(name.Substring("PlayerCountOption_".Length), out int count))
                return new Cue(Sfx.Select, SoundSynth.MajorDegree(Mathf.Clamp(count, 1, 8) - 1));
            if (name.StartsWith("DifficultyOption_", StringComparison.Ordinal))
            {
                string level = name.Substring("DifficultyOption_".Length);
                return new Cue(Sfx.Select, level == "Hard" ? 7f : level == "Medium" ? 4f : 0f);
            }
            if (name.StartsWith("CharacterChoice_", StringComparison.Ordinal)) return new Cue(null);
            if (Array.IndexOf(Quiet, name) >= 0) return new Cue(null);
            if (Array.IndexOf(Forward, name) >= 0) return new Cue(Sfx.UiConfirm);
            if (Array.IndexOf(Backward, name) >= 0) return new Cue(Sfx.UiBack);
            return new Cue(Sfx.UiClick);
        }
    }
}
