using System;
using BaminiLive;

namespace BaminiLiveTests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static void AssertEqual(string name, string expected, string actual)
        {
            if (expected == actual)
            {
                _passed++;
            }
            else
            {
                _failed++;
                Console.WriteLine("FAIL [" + name + "]: expected '" + expected + "' but got '" + actual + "'");
            }
        }

        private static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            // 1. Vowels
            AssertEqual("Vowels", "அஆஇஈஉஊஎஏஐஒஓஔஃ", BaminiEngine.ConvertString("mM,<cCvVIxXxs/"));

            // 2. Consonants & Pulli
            AssertEqual("Pulli", "க்ங் ச்ஞ் ட்ண் த்ந் ப்ம் ய்ர் ல்வ் ழ்ள் ற்ன்",
                BaminiEngine.ConvertString("f;q; r;Q; l;z; j;e; g;k; a;u; y;t; o;s; w;d;"));

            // 3. Vowel signs with க
            AssertEqual("Ka series", "க கா கி கீ கு கூ கெ கே கை கொ கோ கௌ",
                BaminiEngine.ConvertString("f fh fp fP F $ nf Nf if nfh Nfh nfs"));

            // 4. உ -> ஊ upgrades via '+' and '}'
            AssertEqual("U to UU via + and }", "பூ மூ தூ நூ ணூ றூ னூ வூ யூ லூ ளூ ழூ சூ கூ ரூ டூ",
                BaminiEngine.ConvertString("G+ K+ J} E} Z} W} D} T+ A+ Y} S+ O+ R+ F+ U+ L}"));

            // 5. Direct ஊ shortcuts + டி/டீ
            AssertEqual("Direct shortcuts", "டி டீ கூ சூ டூ மூ ரூ ழூ ஸ்ரீ",
                BaminiEngine.ConvertString("b B $ # ^ % & * ="));

            // 6. Grantha & க்ஷ with pre-base vowels
            AssertEqual("Grantha", "ஜ ஷ ஸ ஹ க்ஷ ஜா ஷி ஸீ ஹோ க்ஷெ க்ஷொ க்ஷோ",
                BaminiEngine.ConvertString("[ \\ ] ` f;\\ [h \\p ]P N`h nf;\\ nf;\\h Nf;\\h"));

            // 7. Real Tamil words
            AssertEqual("Colombo", "கொழும்பு", BaminiEngine.ConvertString("nfhOk;G"));
            AssertEqual("Vanakkam", "வணக்கம்", BaminiEngine.ConvertString("tzf;fk;"));
            AssertEqual("Tamil", "தமிழ்", BaminiEngine.ConvertString("jkpo;"));
            AssertEqual("Kanini", "கணினி", BaminiEngine.ConvertString("fzpdp"));
            AssertEqual("Maruthuvam", "மருத்துவம்", BaminiEngine.ConvertString("kUj;Jtk;"));
            AssertEqual("Pournami", "பௌர்ணமி", BaminiEngine.ConvertString("ngsu;zkp"));
            AssertEqual("Kovil", "கோவில்", BaminiEngine.ConvertString("Nfhtpy;"));
            AssertEqual("Chennai", "சென்னை", BaminiEngine.ConvertString("nrd;id"));
            AssertEqual("Pudukkottai", "புதுக்கோட்டை", BaminiEngine.ConvertString("GJf;Nfhl;il"));
            AssertEqual("Numbers & punctuation", "2026 - தமிழ்!", BaminiEngine.ConvertString("2026 - jkpo;!"));

            // 8. Backspace cancels buffered pre-base prefix without sending Backspace to target app
            var engine = new BaminiEngine();
            var a1 = engine.ProcessChar('n');
            AssertEqual("Buffered n handled", "True", a1.Handled.ToString());
            AssertEqual("Buffered n silent", "", a1.TextToSend ?? "");
            var a2 = engine.ProcessBackspace();
            AssertEqual("Backspace cancels n", "True", a2.Handled.ToString());
            AssertEqual("No pending prefix after backspace", "False", engine.HasPendingPrefix.ToString());
            var a3 = engine.ProcessChar('f');
            AssertEqual("Plain ka after cancelled n", "க", a3.TextToSend);

            // 9. Unicode -> Bamini direct checks
            AssertEqual("U2B Colombo", "nfhOk;G", BaminiEngine.ConvertUnicodeToBamini("கொழும்பு"));
            AssertEqual("U2B Vanakkam", "tzf;fk;", BaminiEngine.ConvertUnicodeToBamini("வணக்கம்"));
            AssertEqual("U2B Tamil", "jkpo;", BaminiEngine.ConvertUnicodeToBamini("தமிழ்"));
            AssertEqual("U2B Sri", "=", BaminiEngine.ConvertUnicodeToBamini("ஸ்ரீ"));
            AssertEqual("U2B Ksha series", "f;\\ nf;\\h Nf;\\h if;\\",
                BaminiEngine.ConvertUnicodeToBamini("க்ஷ க்ஷொ க்ஷோ க்ஷை"));
            AssertEqual("U2B Ti Tii", "b B", BaminiEngine.ConvertUnicodeToBamini("டி டீ"));

            // 10. Full round-trip checks: Unicode -> Bamini -> Unicode
            string[] roundTripSamples = new[]
            {
                "அஆஇஈஉஊஎஏஐஒஓஔஃ",
                "க கா கி கீ கு கூ கெ கே கை கொ கோ கௌ",
                "பூ மூ தூ நூ ணூ றூ னூ வூ யூ லூ ளூ ழூ சூ கூ ரூ டூ",
                "ஜ ஷ ஸ ஹ க்ஷ ஸ்ரீ ஜா ஷி ஸீ ஹோ க்ஷெ க்ஷொ க்ஷோ",
                "வணக்கம்! கொழும்பு - தமிழ் கணினி 2026",
                "மருத்துவம் பௌர்ணமி கோவில் சென்னை புதுக்கோட்டை"
            };
            foreach (string sample in roundTripSamples)
            {
                string bamini = BaminiEngine.ConvertUnicodeToBamini(sample);
                string backToUnicode = BaminiEngine.ConvertString(bamini);
                AssertEqual("RoundTrip: " + sample, sample, backToUnicode);
            }

            Console.WriteLine("Tests complete: " + _passed + " passed, " + _failed + " failed.");
            return _failed == 0 ? 0 : 1;
        }
    }
}
