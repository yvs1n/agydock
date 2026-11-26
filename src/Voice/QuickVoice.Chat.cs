using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Threading;

namespace AgyDock
{
    // Quick voice: the typed chat, and moving a chat into the Antigravity app.
    partial class QuickVoice
    {
        // ---- typing ---------------------------------------------------------

        // The text box is open: the same conversation, typed, and not read aloud.
        public bool Typing { get; private set; }
        bool typedTurn;

        public void OpenTyping()
        {
            CutOffForNewTurn();
            Typing = true;
            lastUsed = DateTime.Now;
            State = Phase.Done;
            FinishedAt = DateTime.Now;
            tick.Start();
            Raise();
        }

        public void SendTyped(string text)
        {
            text = (text ?? "").Trim();
            if (text == "") return;
            CutOffForNewTurn();
            Heard = text;
            typedTurn = true;
            Ask(text);
        }

        // Whatever is going on (listening, reading, an answer coming in) stops, and the turn on
        // screen moves up into the history.
        void CutOffForNewTurn()
        {
            followUpDue = followUp = false;
            if (State == Phase.Listening) { stopping = true; StopRecognizer(); }
            StopSpeaking();
            bool cut = (State == Phase.Thinking && !transcribing) || State == Phase.Answering;
            if (cut) Interrupt();
            SaveTurn(cut);
            transcribing = false;
            turnNotes.Clear();
            Notice = "";
            Heard = Partial = Answer = Status = "";
        }

        // ---- opening the chat in Antigravity --------------------------------

        public string Notice { get; private set; } // about opening it, under the chat

        // Opens the current Quick Voice conversation as a new chat in the Antigravity desktop app.
        public void OpenInAgy()
        {
            var turns = new List<QuickTurn>(history);
            if (Heard != "" && State != Phase.Listening) turns.Add(Current);
            if (turns.Count == 0) { Notice = "Nothing to open yet."; Raise(); return; }

            string prompt;
            if (turns.Count == 1 && string.IsNullOrEmpty(turns[0].Text))
            {
                prompt = turns[0].Heard;
            }
            else
            {
                var sb = new StringBuilder("Continue this conversation from AgyDock Quick Voice:\n\n");
                foreach (var t in turns)
                {
                    sb.Append("User: ").Append(t.Heard).Append("\n\n");
                    foreach (string note in t.Notes) sb.Append("(").Append(note).Append(")\n\n");
                    if (t.Text != "") sb.Append("Antigravity: ").Append(t.Text).Append("\n\n");
                }
                prompt = sb.ToString().Trim();
            }

            Notice = "Opening in Antigravity…";
            Raise();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool ok = AgyWatcher.StartNewChatInAntigravity(prompt, true, true);
                ui.BeginInvoke(new Action(() =>
                {
                    Notice = ok ? "" : "Couldn't open chat in Antigravity.";
                    Raise();
                }));
            });
        }

        // Forgets this private conversation: the chat on the notch and what Antigravity remembers of it.
        // The panel closes, and the next question starts a new one.
        public void ClearChat()
        {
            followUpDue = followUp = false;
            Typing = false;
            if (State == Phase.Listening) { stopping = true; StopRecognizer(); }
            StopSpeaking();
            KillAgy();
            ignoreTurns = 0;
            transcribing = false;
            Notice = "";
            history.Clear();
            turnNotes.Clear();
            Heard = Partial = Answer = Status = "";
            State = Phase.Idle;
            tick.Stop();
            Raise();
        }
    }
}
