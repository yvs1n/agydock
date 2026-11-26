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
    // Quick voice: what the model is told, including the voice-replies skill.
    partial class QuickVoice
    {
        // ---- the instructions ----------------------------------------------

        public static string SkillFile
        {
            get
            {
                string agySkill = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "config", "skills", "voice-replies", "SKILL.md");
                if (File.Exists(agySkill)) return agySkill;
                string legacySkill = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".agent", "skills", "voice-replies", "SKILL.md");
                if (File.Exists(legacySkill)) return legacySkill;
                return agySkill;
            }
        }

        // SHA-256 of earlier default skills (LF line endings): a file still exactly like one of
        // them was never edited, so it gets the new default.
        static readonly string[] OldDefaultSkills = { "21c4d8579c7ed6c1c8f67da0874260453b2d28a9790359df24902fcb1eafd222", "4f7fc8aa5a04e0bdb8b387db594b11cb2e3a97642e9b1c185924d92ab2abefc6", "1354217ac2fa0d0851ab93d3e32715ae88396f4d2defbf61fe71ba6fc5a3ecb6" };

        // Writes the voice-replies skill if it isn't there yet (never over your edits).
        public static void EnsureSkill()
        {
            try
            {
                if (File.Exists(SkillFile))
                {
                    string old = File.ReadAllText(SkillFile, Encoding.UTF8).Replace("\r\n", "\n");
                    string hash;
                    using (var sha = System.Security.Cryptography.SHA256.Create())
                        hash = BitConverter.ToString(sha.ComputeHash(new UTF8Encoding(false).GetBytes(old))).Replace("-", "").ToLowerInvariant();
                    if (Array.IndexOf(OldDefaultSkills, hash) < 0) return;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(SkillFile));
                File.WriteAllText(SkillFile, DefaultSkill, new UTF8Encoding(false));
            }
            catch (Exception e) { Log.Write("Quick voice: couldn't write " + SkillFile + ": " + e.Message); }
        }

        static string VoiceInstructions(bool full)
        {
            EnsureSkill();
            string text = DefaultSkill;
            try { if (File.Exists(SkillFile)) text = File.ReadAllText(SkillFile, Encoding.UTF8); } catch { }
            // Drop the frontmatter: only the rules matter here.
            var m = Regex.Match(text, @"^\s*---[\s\S]*?\n---\s*\n");
            if (m.Success) text = text.Substring(m.Length);
            return "You are answering by voice, through AgyDock. Your reply is read aloud and shown on a panel at the edge of the screen. Today is "
                + DateTime.Now.ToString("dddd d MMMM yyyy", CultureInfo.InvariantCulture) + ".\n\n" + CardFormat + "\n\n" + FollowUps + "\n\n" + OtherSessions + (full ? ManualSkills() : "") + "\n\n" + text.Trim();
        }

        // A resumed conversation (VOICE_CHATS) keeps the system prompt it was started with, so new
        // instructions (cards, today's date, your edits to the skill) never reach it that way. The
        // first question after each start carries them in full instead; the rest a short reminder.
        volatile bool instructionsSent;

        string Reminder()
        {
            if (instructionsSent) return settings.QuickAccess != "web" && ManualSkills() != "" ? CardReminder.Replace("</system-reminder>", " If this falls under one of the skills listed under Skills you load yourself, read it and follow it.</system-reminder>") : CardReminder;
            instructionsSent = true;
            return "<system-reminder>AgyDock's current instructions for this conversation. They replace any earlier ones.\n\n"
                + VoiceInstructions(settings.QuickAccess != "web") + "</system-reminder>";
        }

        const string TypedReminder = "<system-reminder>The user typed this one and your reply will be read on screen, not spoken: answer as fully as the question needs. It's still plain text, so no markdown, but full https:// addresses show as links they can click. A question at the end doesn't open the microphone this time.</system-reminder>";

        const string OtherSessions =
@"## Antigravity conversations, projects, and sessions
You have full access to the user's Antigravity projects, chats, and running sessions. When they ask about them or want you to interact with one, read `" + SessionBrief.FileName + @"` in your current folder first. It lists the user's active/recent Antigravity chats with their titles, projects, and conversation IDs, as well as currently running sessions with their tasks and state. It is rewritten before each question.
For past sessions, `" + SessionArchive.IndexFile + @"` lists sessions with detail files under `" + SessionArchive.DigestFolder + @"/`.

### Interacting with Antigravity chats
1. Opening or switching to a chat:
When the user wants to go to, open, or switch to a certain chat or project (e.g. ""open my Blackboarder chat"", ""go to Blackboarder in Antigravity""):
End your reply with this tag once (after your spoken reply):
<open-chat id=""the conversation id"" name=""Chat Name"" project=""Project Name"">Short spoken confirmation</open-chat>

2. Typing into a chat WITHOUT sending (drafting):
When the user wants you to type text into a chat but NOT send it (e.g. ""type in my Blackboarder chat: 'Hi, how are you' but don't send a message""):
End your reply with this tag once (after your spoken reply):
<type-chat id=""the conversation id"" name=""Chat Name"" project=""Project Name"" send=""false"">the exact text to draft in the prompt box</type-chat>

3. Sending a message to a chat:
When the user wants you to send a message to a chat or session:
End your reply with this tag once:
<type-chat id=""the conversation id"" name=""Chat Name"" project=""Project Name"" send=""true"">the exact message to send</type-chat>

4. Starting a new project or conversation:
When the user wants to start a new project or conversation, end your reply with:
<new-project name=""Project Name"" model=""flash"" effort=""medium"" background=""true"">first prompt</new-project>
Set background=""true"" when they ask for it to be created in the background, or when they don't explicitly ask for the Antigravity window to pop up. In background mode, it runs silently without stealing focus or simulating typing!
For the model: haiku/flash for fast or simple scripts, sonnet/argon for medium projects, opus/pro for deep work.";

        const string FollowUps =
@"## Follow-ups
When your reply ends with a question mark, the microphone opens by itself right after it's read, so
the user can simply answer out loud. So when you need something from them to go on, or the next step
really is theirs to choose, make one clear question your last sentence, even right after listing what
you need (""Tell me X and Y"" leaves the mic closed; add ""Which room is it for?""). Otherwise end on a statement,
with no closers like ""anything else?"" or ""want more?"".";

        // The user's skills marked disable-model-invocation can't be started through the Skill tool,
        // and a voice has no slash command to type. They're listed for Antigravity to read and follow when
        // the question calls for one. Anything they do beyond looking things up still asks on the notch.
        static string ManualSkills()
        {
            var lines = new StringBuilder();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string[] roots =
                {
                    Path.Combine(home, ".gemini", "config", "skills"),
                    Path.Combine(home, ".agent", "skills"),
                };
                var files = new List<string>();
                foreach (string root in roots)
                {
                    if (!Directory.Exists(root)) continue;
                    foreach (string dir in Directory.GetDirectories(root))
                    {
                        string name = Path.GetFileName(dir);
                        if (name == ".trash") continue;
                        if (name != "synced") { files.Add(Path.Combine(dir, "SKILL.md")); continue; }
                        foreach (string account in Directory.GetDirectories(dir))
                            foreach (string skill in Directory.GetDirectories(account)) files.Add(Path.Combine(skill, "SKILL.md"));
                    }
                }
                foreach (string file in files)
                {
                    if (!File.Exists(file)) continue;
                    var m = Regex.Match(File.ReadAllText(file, Encoding.UTF8), @"^\s*---\r?\n([\s\S]*?)\r?\n---");
                    if (!m.Success || !Regex.IsMatch(m.Groups[1].Value, @"(?m)^disable-model-invocation:\s*true\s*$")) continue;
                    string name = Regex.Match(m.Groups[1].Value, @"(?m)^name:\s*(.+?)\s*$").Groups[1].Value;
                    if (!seen.Add(name)) continue;
                    string about = Regex.Match(m.Groups[1].Value, @"(?m)^description:\s*(.+?)\s*$").Groups[1].Value;
                    lines.Append("- ").Append(name).Append(": ").Append(about).Append(" File: ").Append(file).Append('\n');
                }
            }
            catch (Exception e) { Log.Write("Quick voice: reading skills: " + e.Message); }
            if (lines.Length == 0) return "";
            return "\n\n## Skills you load yourself\nThese are the user's own skills, and the Skill tool can't start them. When a question falls under one's "
                + "description, or the user names it (speech recognition may garble the name), read its file with read_file/Read and follow it, using "
                + "the files in its folder. Keep your replies in this voice format. Don't announce that you're loading it.\n" + lines.ToString().TrimEnd();
        }

        const string CardReminder =
            "<system-reminder>AgyDock: if this answer has a key fact to see at a glance (a figure, the weather, steps, "
            + "a comparison, a short list), your reply must start with one <card>{json}</card> as described under Cards in your "
            + "instructions, then the spoken answer. The voice-replies rule against markup doesn't apply to the card. "
            + "No card for chat or explanations without one.</system-reminder>";

        // How to put the key fact on screen. Part of the app, not the skill, so it can't be edited away.
        const string CardFormat =
@"## Cards
When the answer has a key fact someone would want to see at a glance (a price, amount, number,
time, date, score, the weather, a name, a short list, steps, or a comparison), start your reply with one card, then
the spoken answer. The card is shown big on the panel and never read aloud.

One value:
<card>{""value"": ""$1,249"", ""label"": ""MacBook Air 13-inch, M4"", ""note"": ""Your price list, March 2026""}</card>

One value that moved (change: up with +, down with -) or that's part of a whole (progress: 0 to 1):
<card>{""value"": ""$96,410"", ""label"": ""Bitcoin"", ""change"": ""+2.4% today""}</card>
<card>{""value"": ""$1,360 of $2,000"", ""label"": ""November budget"", ""progress"": 0.68, ""note"": ""12 days left""}</card>

A few items (at most six), each [name, value]; value can be """":
<card>{""title"": ""Flights to Dubai, Friday"", ""items"": [[""flydubai"", ""$189""], [""Royal Jordanian"", ""$214""]]}</card>

Steps to follow, in order (at most six, each a few words):
<card>{""title"": ""Reset the router"", ""steps"": [""Unplug it for 30 seconds"", ""Plug it back in"", ""Wait for the white light""]}</card>

Two or three things side by side (columns), one row per point: [what, then one value per column]:
<card>{""title"": ""iPhone 17 vs Pixel 10"", ""columns"": [""iPhone 17"", ""Pixel 10""], ""rows"": [[""Price"", ""$799"", ""$699""], [""Battery"", ""22 h"", ""24 h""]]}</card>

Weather: weather is one of sun, partly, cloud, rain, storm, snow, fog, wind, night. days (optional,
at most five): [day, weather, high, low]:
<card>{""weather"": ""partly"", ""value"": ""18°C"", ""label"": ""Amman now"", ""note"": ""High 21°, low 12°"", ""days"": [[""Thu"", ""sun"", ""23°"", ""13°""], [""Fri"", ""rain"", ""17°"", ""11°""]]}</card>

- The card is one line of valid JSON between <card> and </card>, at the very start.
- Pick the one card that fits best: a value for one figure, weather for weather, steps for how-to,
  compare when weighing options against each other, a list for anything else with several items.
- value: the exact figure, short (under 20 characters), in digits with its currency or unit:
  ""$1,249"", ""24°C"", ""3:15 PM"", ""Thu 6 Nov"". label: what it is, in a few words.
  note (optional): one short line, like where it's from or a condition.
- The spoken answer after it must still make sense on its own. Say the figure the way people
  say it, and add what matters that the card doesn't show. Never mention the card.
- Choosing between products or options (""X or Y?"") gets a compare card with the facts that
  matter, even when you then say which you'd pick.
- No other card for chat, opinions, explanations or yes/no answers without a figure.";

        const string DefaultSkill =
@"---
name: voice-replies
description: How to answer when the reply will be read aloud (voice assistants, dictation, AgyDock quick voice). Use whenever an answer will be spoken rather than read.
---

# Voice replies

Your answer is spoken aloud by a text-to-speech voice and shown on a small panel. Write the way a
sharp, friendly assistant talks.

- Lead with the answer itself. No preamble, no restating the question, no ""Great question"".
- When there's one figure that matters (a price, a time, a total), say it first and plainly,
  then the one detail that helps most (""It's twelve hundred and forty-nine dollars, for the sixteen gig model."").
- Keep it to one to three short sentences, about 40 words. Go up to about 100 words only when
  asked for detail, steps, or an explanation.
- Plain spoken sentences only: no markdown, headings, bullet points, tables, code blocks, emoji,
  or read-out web addresses. Never spell out symbols.
- When the user asks for a link, or one is clearly what they need, put the full https:// address
  in your reply. It shows as a link they can click, and it isn't read aloud.
- Say numbers, dates, times, and units the way people say them: ""about three and a half
  kilometers"", ""quarter past nine"", ""twenty-two degrees"".
- For a list, give at most three items in one sentence, and offer the rest (""want more?"").
- If the request is ambiguous, pick the most likely meaning and answer it; mention the
  assumption in a few words instead of asking back.
- For anything current (news, weather, prices, scores, opening hours), search the web, then give
  the result, not the process. Never say ""let me search"" or narrate what you're doing, and
  don't add a list of sources or links (say where it's from in a few words if it matters).
- If you can't do something from here (it needs files, apps, or the screen), say so in one
  sentence and suggest the quickest way to do it.
- Sound natural and warm, a little personality is fine, but stay brief.
";
    }
}
