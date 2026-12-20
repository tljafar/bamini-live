using System;
using System.Collections.Generic;
using System.Text;

namespace BaminiLive
{
    public struct EngineAction
    {
        public bool Handled;
        public int Backspaces;
        public string TextToSend;

        public static EngineAction PassThrough()
        {
            return new EngineAction { Handled = false, Backspaces = 0, TextToSend = null };
        }

        public static EngineAction ConsumeSilent()
        {
            return new EngineAction { Handled = true, Backspaces = 0, TextToSend = null };
        }

        public static EngineAction Emit(string text, int backspaces = 0)
        {
            return new EngineAction { Handled = true, Backspaces = backspaces, TextToSend = text };
        }
    }

    /// <summary>
    /// Stateful live Bamini-to-Tamil-Unicode keystroke engine.
    /// Buffers pre-base vowel signs (n=ெ, N=ே, i=ை) and reorders them after the consonant,
    /// handles split vowels (nfh=கொ, Nfh=கோ, nfs=கௌ, xs=ஔ), and upgrades உ-forms to ஊ-forms on '+' / '}'.
    /// </summary>
    public class BaminiEngine
    {
        private enum LastOutputKind
        {
            None,
            ConsonantBase,
            KombuE,       // Consonant + ெ (can upgrade with 'h' -> ொ or 's' -> ௌ)
            KombuEe,      // Consonant + ே (can upgrade with 'h' -> ோ)
            KombuAi,      // Consonant + ை
            VowelO,       // ஒ (can upgrade with 's' -> ஔ)
            EndsWithU     // Ends with ு U+0BC1 (can upgrade with '+' or '}' -> ூ U+0BC2)
        }

        private char _pendingPrefix = '\0'; // 'n' (ெ), 'N' (ே), 'i' (ை), or '\0'
        private LastOutputKind _lastKind = LastOutputKind.None;
        private string _lastConsonant = null;

        private static readonly Dictionary<char, string> BaseConsonants = new Dictionary<char, string>
        {
            { 'f', "\u0B95" }, // க
            { 'q', "\u0B99" }, // ங
            { 'r', "\u0B9A" }, // ச
            { 'Q', "\u0B9E" }, // ஞ
            { 'l', "\u0B9F" }, // ட
            { 'z', "\u0BA3" }, // ண
            { 'j', "\u0BA4" }, // த
            { 'e', "\u0BA8" }, // ந
            { 'g', "\u0BAA" }, // ப
            { 'k', "\u0BAE" }, // ம
            { 'a', "\u0BAF" }, // ய
            { 'u', "\u0BB0" }, // ர
            { 'y', "\u0BB2" }, // ல
            { 't', "\u0BB5" }, // வ
            { 'o', "\u0BB4" }, // ழ
            { 's', "\u0BB3" }, // ள
            { 'w', "\u0BB1" }, // ற
            { 'd', "\u0BA9" }, // ன
            { '[', "\u0B9C" }, // ஜ
            { '\\', "\u0BB7" }, // ஷ
            { ']', "\u0BB8" }, // ஸ
            { '`', "\u0BB9" }, // ஹ
            { '{', "\u0B95\u0BCD\u0BB7" } // க்ஷ
        };

        private static readonly Dictionary<char, string> IndependentVowels = new Dictionary<char, string>
        {
            { 'm', "\u0B85" }, // அ
            { 'M', "\u0B86" }, // ஆ
            { ',', "\u0B87" }, // இ
            { '<', "\u0B88" }, // ஈ
            { 'c', "\u0B89" }, // உ
            { 'C', "\u0B8A" }, // ஊ
            { 'v', "\u0B8E" }, // எ
            { 'V', "\u0B8F" }, // ஏ
            { 'I', "\u0B90" }, // ஐ
            { 'x', "\u0B92" }, // ஒ
            { 'X', "\u0B93" }, // ஓ
            { '/', "\u0B83" }  // ஃ
        };

        private static readonly Dictionary<char, string> UForms = new Dictionary<char, string>
        {
            { 'F', "\u0B95\u0BC1" }, // கு
            { 'R', "\u0B9A\u0BC1" }, // சு
            { 'L', "\u0B9F\u0BC1" }, // டு
            { 'Z', "\u0BA3\u0BC1" }, // ணு
            { 'J', "\u0BA4\u0BC1" }, // து
            { 'E', "\u0BA8\u0BC1" }, // நு
            { 'G', "\u0BAA\u0BC1" }, // பு
            { 'K', "\u0BAE\u0BC1" }, // மு
            { 'A', "\u0BAF\u0BC1" }, // யு
            { 'U', "\u0BB0\u0BC1" }, // ரு
            { 'Y', "\u0BB2\u0BC1" }, // லு
            { 'T', "\u0BB5\u0BC1" }, // வு
            { 'O', "\u0BB4\u0BC1" }, // ழு
            { 'S', "\u0BB3\u0BC1" }, // ளு
            { 'W', "\u0BB1\u0BC1" }, // று
            { 'D', "\u0BA9\u0BC1" }  // னு
        };

        private static readonly Dictionary<char, string> DirectSpecialForms = new Dictionary<char, string>
        {
            { 'b', "\u0B9F\u0BBF" }, // டி
            { 'B', "\u0B9F\u0BC0" }, // டீ
            { '$', "\u0B95\u0BC2" }, // கூ
            { '#', "\u0B9A\u0BC2" }, // சூ
            { '^', "\u0B9F\u0BC2" }, // டூ
            { '%', "\u0BAE\u0BC2" }, // மூ
            { '&', "\u0BB0\u0BC2" }, // ரூ
            { '*', "\u0BB4\u0BC2" }, // ழூ
            { '=', "\u0BB8\u0BCD\u0BB0\u0BC0" } // ஸ்ரீ
        };

        private static readonly Dictionary<char, string> PostModifiers = new Dictionary<char, string>
        {
            { ';', "\u0BCD" }, // ் (Pulli)
            { 'h', "\u0BBE" }, // ா
            { 'p', "\u0BBF" }, // ி
            { 'P', "\u0BC0" }  // ீ
        };

        public bool HasPendingPrefix
        {
            get { return _pendingPrefix != '\0'; }
        }

        public string PendingPrefixDisplay
        {
            get
            {
                if (_pendingPrefix == 'n') return "\u0BC6";
                if (_pendingPrefix == 'N') return "\u0BC7";
                if (_pendingPrefix == 'i') return "\u0BC8";
                return string.Empty;
            }
        }

        public void Reset()
        {
            _pendingPrefix = '\0';
            _lastKind = LastOutputKind.None;
            _lastConsonant = null;
        }

        /// <summary>
        /// Handles Backspace key. If a pre-base vowel is buffered, cancels it silently.
        /// Otherwise resets state and lets Backspace pass through to the target app.
        /// </summary>
        public EngineAction ProcessBackspace()
        {
            if (_pendingPrefix != '\0')
            {
                _pendingPrefix = '\0';
                return EngineAction.ConsumeSilent();
            }

            _lastKind = LastOutputKind.None;
            _lastConsonant = null;
            return EngineAction.PassThrough();
        }

        public EngineAction ProcessChar(char ch)
        {
            // 1. Pre-base vowel keys: n (ெ), N (ே), i (ை)
            if (ch == 'n' || ch == 'N' || ch == 'i')
            {
                _pendingPrefix = ch;
                _lastKind = LastOutputKind.None;
                _lastConsonant = null;
                return EngineAction.ConsumeSilent();
            }

            // 2. If a pre-base vowel is pending, combine with the next consonant
            if (_pendingPrefix != '\0')
            {
                char prefix = _pendingPrefix;
                _pendingPrefix = '\0';

                string consonant;
                if (BaseConsonants.TryGetValue(ch, out consonant))
                {
                    string vowelSign;
                    LastOutputKind nextKind;
                    if (prefix == 'n')
                    {
                        vowelSign = "\u0BC6"; // ெ
                        nextKind = LastOutputKind.KombuE;
                    }
                    else if (prefix == 'N')
                    {
                        vowelSign = "\u0BC7"; // ே
                        nextKind = LastOutputKind.KombuEe;
                    }
                    else
                    {
                        vowelSign = "\u0BC8"; // ை
                        nextKind = LastOutputKind.KombuAi;
                    }

                    _lastKind = nextKind;
                    _lastConsonant = consonant;
                    return EngineAction.Emit(consonant + vowelSign);
                }

                // Non-consonant after pre-base key: fall through to process the new char normally
                _lastKind = LastOutputKind.None;
                _lastConsonant = null;
            }

            // 3. Context-sensitive upgrades based on the previous emitted glyph
            if (ch == 'h')
            {
                if (_lastKind == LastOutputKind.KombuE)
                {
                    _lastKind = LastOutputKind.None;
                    _lastConsonant = null;
                    return EngineAction.Emit("\u0BCA", backspaces: 1); // ெ -> ொ
                }
                if (_lastKind == LastOutputKind.KombuEe)
                {
                    _lastKind = LastOutputKind.None;
                    _lastConsonant = null;
                    return EngineAction.Emit("\u0BCB", backspaces: 1); // ே -> ோ
                }
            }

            if (ch == 's')
            {
                if (_lastKind == LastOutputKind.KombuE)
                {
                    _lastKind = LastOutputKind.None;
                    _lastConsonant = null;
                    return EngineAction.Emit("\u0BCC", backspaces: 1); // ெ + ள -> ௌ
                }
                if (_lastKind == LastOutputKind.VowelO)
                {
                    _lastKind = LastOutputKind.None;
                    _lastConsonant = null;
                    return EngineAction.Emit("\u0B94", backspaces: 1); // ஒ + ள -> ஔ
                }
            }

            // Support n+f+;+\ -> க்ஷெ, N+f+;+\ -> க்ஷே, i+f+;+\ -> க்ஷை
            if (ch == ';' && _lastConsonant == "\u0B95" &&
                (_lastKind == LastOutputKind.KombuE || _lastKind == LastOutputKind.KombuEe || _lastKind == LastOutputKind.KombuAi))
            {
                _pendingPrefix = _lastKind == LastOutputKind.KombuE ? 'n'
                               : _lastKind == LastOutputKind.KombuEe ? 'N'
                               : 'i';
                _lastKind = LastOutputKind.None;
                _lastConsonant = null;
                return EngineAction.Emit("\u0BCD", backspaces: 1); // replace ெ/ே/ை with ், keep prefix for ஷ
            }

            // Upgrade உ-form (ends with ு) to ஊ-form (ூ) on '+' or '}'
            if ((ch == '+' || ch == '}') && _lastKind == LastOutputKind.EndsWithU)
            {
                _lastKind = LastOutputKind.None;
                _lastConsonant = null;
                return EngineAction.Emit("\u0BC2", backspaces: 1); // ு -> ூ
            }

            // 4. Base consonants
            string baseConsonant;
            if (BaseConsonants.TryGetValue(ch, out baseConsonant))
            {
                _lastKind = LastOutputKind.ConsonantBase;
                _lastConsonant = baseConsonant;
                return EngineAction.Emit(baseConsonant);
            }

            // 5. Independent vowels
            string vowel;
            if (IndependentVowels.TryGetValue(ch, out vowel))
            {
                _lastKind = (ch == 'x') ? LastOutputKind.VowelO : LastOutputKind.None;
                _lastConsonant = null;
                return EngineAction.Emit(vowel);
            }

            // 6. உ-forms (கு, சு, டு, ...)
            string uForm;
            if (UForms.TryGetValue(ch, out uForm))
            {
                _lastKind = LastOutputKind.EndsWithU;
                _lastConsonant = null;
                return EngineAction.Emit(uForm);
            }

            // 7. Direct special forms (டி, டீ, கூ, சூ, டூ, மூ, ரூ, ழூ, ஸ்ரீ)
            string special;
            if (DirectSpecialForms.TryGetValue(ch, out special))
            {
                _lastKind = LastOutputKind.None;
                _lastConsonant = null;
                return EngineAction.Emit(special);
            }

            // 8. Post-base modifiers (;, h, p, P)
            string postMod;
            if (PostModifiers.TryGetValue(ch, out postMod))
            {
                _lastKind = LastOutputKind.None;
                _lastConsonant = null;
                return EngineAction.Emit(postMod);
            }

            // 9. Anything else (numbers, spaces, punctuation) passes through untouched
            _lastKind = LastOutputKind.None;
            _lastConsonant = null;
            return EngineAction.PassThrough();
        }

        /// <summary>
        /// Converts a complete Bamini string to Tamil Unicode using the exact same live engine (DRY).
        /// </summary>
        public static string ConvertString(string baminiText)
        {
            if (string.IsNullOrEmpty(baminiText)) return string.Empty;

            var engine = new BaminiEngine();
            var sb = new StringBuilder(baminiText.Length * 2);

            for (int i = 0; i < baminiText.Length; i++)
            {
                char ch = baminiText[i];
                var action = engine.ProcessChar(ch);
                if (!action.Handled)
                {
                    sb.Append(ch);
                    continue;
                }

                if (action.Backspaces > 0 && sb.Length >= action.Backspaces)
                {
                    sb.Length -= action.Backspaces;
                }

                if (!string.IsNullOrEmpty(action.TextToSend))
                {
                    sb.Append(action.TextToSend);
                }
            }

            return sb.ToString();
        }

        private static readonly Dictionary<char, string> UnicodeToBaminiVowels = new Dictionary<char, string>
        {
            { '\u0B85', "m" },  // அ
            { '\u0B86', "M" },  // ஆ
            { '\u0B87', "," },  // இ
            { '\u0B88', "<" },  // ஈ
            { '\u0B89', "c" },  // உ
            { '\u0B8A', "C" },  // ஊ
            { '\u0B8E', "v" },  // எ
            { '\u0B8F', "V" },  // ஏ
            { '\u0B90', "I" },  // ஐ
            { '\u0B92', "x" },  // ஒ
            { '\u0B93', "X" },  // ஓ
            { '\u0B94', "xs" }, // ஔ
            { '\u0B83', "/" }   // ஃ
        };

        private static readonly Dictionary<char, string> UnicodeToBaminiConsonants = new Dictionary<char, string>
        {
            { '\u0B95', "f" },  // க
            { '\u0B99', "q" },  // ங
            { '\u0B9A', "r" },  // ச
            { '\u0B9E', "Q" },  // ஞ
            { '\u0B9F', "l" },  // ட
            { '\u0BA3', "z" },  // ண
            { '\u0BA4', "j" },  // த
            { '\u0BA8', "e" },  // ந
            { '\u0BAA', "g" },  // ப
            { '\u0BAE', "k" },  // ம
            { '\u0BAF', "a" },  // ய
            { '\u0BB0', "u" },  // ர
            { '\u0BB2', "y" },  // ல
            { '\u0BB5', "t" },  // வ
            { '\u0BB4', "o" },  // ழ
            { '\u0BB3', "s" },  // ள
            { '\u0BB1', "w" },  // ற
            { '\u0BA9', "d" },  // ன
            { '\u0B9C', "[" },  // ஜ
            { '\u0BB7', "\\" }, // ஷ
            { '\u0BB8', "]" },  // ஸ
            { '\u0BB9', "`" }   // ஹ
        };

        private static readonly Dictionary<char, string> UnicodeConsonantToBaminiU = new Dictionary<char, string>
        {
            { '\u0B95', "F" }, // கு
            { '\u0B9A', "R" }, // சு
            { '\u0B9F', "L" }, // டு
            { '\u0BA3', "Z" }, // ணு
            { '\u0BA4', "J" }, // து
            { '\u0BA8', "E" }, // நு
            { '\u0BAA', "G" }, // பு
            { '\u0BAE', "K" }, // மு
            { '\u0BAF', "A" }, // யு
            { '\u0BB0', "U" }, // ரு
            { '\u0BB2', "Y" }, // லு
            { '\u0BB5', "T" }, // வு
            { '\u0BB4', "O" }, // ழு
            { '\u0BB3', "S" }, // ளு
            { '\u0BB1', "W" }, // று
            { '\u0BA9', "D" }  // னு
        };

        private static readonly Dictionary<char, string> UnicodeConsonantToBaminiUu = new Dictionary<char, string>
        {
            { '\u0B95', "$" },  // கூ
            { '\u0B9A', "R+" }, // சூ
            { '\u0B9F', "L}" }, // டூ
            { '\u0BA3', "Z}" }, // ணூ
            { '\u0BA4', "J}" }, // தூ
            { '\u0BA8', "E}" }, // நூ
            { '\u0BAA', "G+" }, // பூ
            { '\u0BAE', "K+" }, // மூ
            { '\u0BAF', "A+" }, // யூ
            { '\u0BB0', "&" },  // ரூ
            { '\u0BB2', "Y}" }, // லூ
            { '\u0BB5', "T+" }, // வூ
            { '\u0BB4', "O+" }, // ழூ
            { '\u0BB3', "S+" }, // ளூ
            { '\u0BB1', "W}" }, // றூ
            { '\u0BA9', "D}" }  // னூ
        };

        /// <summary>
        /// Converts Tamil Unicode text back to legacy Bamini encoding.
        /// </summary>
        public static string ConvertUnicodeToBamini(string unicodeText)
        {
            if (string.IsNullOrEmpty(unicodeText)) return string.Empty;

            var sb = new StringBuilder(unicodeText.Length * 2);
            int i = 0;

            while (i < unicodeText.Length)
            {
                // 1. Special ligature: ஸ்ரீ (U+0BB8 U+0BCD U+0BB0 U+0BC0)
                if (i + 3 < unicodeText.Length &&
                    unicodeText[i] == '\u0BB8' &&
                    unicodeText[i + 1] == '\u0BCD' &&
                    unicodeText[i + 2] == '\u0BB0' &&
                    unicodeText[i + 3] == '\u0BC0')
                {
                    sb.Append('=');
                    i += 4;
                    continue;
                }

                // 2. Special conjunct: க்ஷ (U+0B95 U+0BCD U+0BB7) + optional vowel sign
                if (i + 2 < unicodeText.Length &&
                    unicodeText[i] == '\u0B95' &&
                    unicodeText[i + 1] == '\u0BCD' &&
                    unicodeText[i + 2] == '\u0BB7')
                {
                    char next = (i + 3 < unicodeText.Length) ? unicodeText[i + 3] : '\0';
                    string combined;
                    if (TryCombineConsonantWithVowelSign('\0', "f;\\", next, out combined))
                    {
                        sb.Append(combined);
                        i += 4;
                    }
                    else
                    {
                        sb.Append("f;\\");
                        i += 3;
                    }
                    continue;
                }

                char ch = unicodeText[i];

                // 3. Consonant + optional vowel sign
                string baminiBase;
                if (UnicodeToBaminiConsonants.TryGetValue(ch, out baminiBase))
                {
                    char next = (i + 1 < unicodeText.Length) ? unicodeText[i + 1] : '\0';
                    string combined;
                    if (TryCombineConsonantWithVowelSign(ch, baminiBase, next, out combined))
                    {
                        sb.Append(combined);
                        i += 2;
                    }
                    else
                    {
                        sb.Append(baminiBase);
                        i += 1;
                    }
                    continue;
                }

                // 4. Independent vowels
                string baminiVowel;
                if (UnicodeToBaminiVowels.TryGetValue(ch, out baminiVowel))
                {
                    sb.Append(baminiVowel);
                    i += 1;
                    continue;
                }

                // 5. Pass through everything else (spaces, digits, punctuation, English)
                sb.Append(ch);
                i += 1;
            }

            return sb.ToString();
        }

        private static bool TryCombineConsonantWithVowelSign(char unicodeConsonant, string baminiBase, char vowelSign, out string result)
        {
            switch (vowelSign)
            {
                case '\u0BCD': // ்
                    result = baminiBase + ";";
                    return true;
                case '\u0BBE': // ா
                    result = baminiBase + "h";
                    return true;
                case '\u0BBF': // ி
                    result = (unicodeConsonant == '\u0B9F') ? "b" : (baminiBase + "p");
                    return true;
                case '\u0BC0': // ீ
                    result = (unicodeConsonant == '\u0B9F') ? "B" : (baminiBase + "P");
                    return true;
                case '\u0BC1': // ு
                    if (UnicodeConsonantToBaminiU.TryGetValue(unicodeConsonant, out result))
                        return true;
                    result = baminiBase;
                    return false;
                case '\u0BC2': // ூ
                    if (UnicodeConsonantToBaminiUu.TryGetValue(unicodeConsonant, out result))
                        return true;
                    result = baminiBase;
                    return false;
                case '\u0BC6': // ெ
                    result = "n" + baminiBase;
                    return true;
                case '\u0BC7': // ே
                    result = "N" + baminiBase;
                    return true;
                case '\u0BC8': // ை
                    result = "i" + baminiBase;
                    return true;
                case '\u0BCA': // ொ
                    result = "n" + baminiBase + "h";
                    return true;
                case '\u0BCB': // ோ
                    result = "N" + baminiBase + "h";
                    return true;
                case '\u0BCC': // ௌ
                    result = "n" + baminiBase + "s";
                    return true;
                default:
                    result = null;
                    return false;
            }
        }
    }
}
