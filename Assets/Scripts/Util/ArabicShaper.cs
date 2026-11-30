using System.Text;

namespace BlindDriver.Util
{
    // Minimal Arabic shaper for legacy UI Text: contextual presentation forms + RTL reversal.
    // Table row layout: [base, isolated, final, initial, medial]; initial==0 => does not connect to next.
    public static class ArabicShaper
    {
        static readonly ushort[][] T = {
            R(0x0621,0xFE80,0,0,0),                  // hamza (never connects)
            R(0x0622,0xFE81,0xFE82,0,0),             // alef madda
            R(0x0623,0xFE83,0xFE84,0,0),             // alef hamza above
            R(0x0624,0xFE85,0xFE86,0,0),             // waw hamza
            R(0x0625,0xFE87,0xFE88,0,0),             // alef hamza below
            R(0x0626,0xFE89,0xFE8A,0xFE8B,0xFE8C),   // yeh hamza
            R(0x0627,0xFE8D,0xFE8E,0,0),             // alef
            R(0x0628,0xFE8F,0xFE90,0xFE91,0xFE92),   // beh
            R(0x0629,0xFE93,0xFE94,0,0),             // teh marbuta
            R(0x062A,0xFE95,0xFE96,0xFE97,0xFE98),   // teh
            R(0x062B,0xFE99,0xFE9A,0xFE9B,0xFE9C),   // theh
            R(0x062C,0xFE9D,0xFE9E,0xFE9F,0xFEA0),   // jeem
            R(0x062D,0xFEA1,0xFEA2,0xFEA3,0xFEA4),   // hah
            R(0x062E,0xFEA5,0xFEA6,0xFEA7,0xFEA8),   // khah
            R(0x062F,0xFEA9,0xFEAA,0,0),             // dal
            R(0x0630,0xFEAB,0xFEAC,0,0),             // thal
            R(0x0631,0xFEAD,0xFEAE,0,0),             // reh
            R(0x0632,0xFEAF,0xFEB0,0,0),             // zain
            R(0x0633,0xFEB1,0xFEB2,0xFEB3,0xFEB4),   // seen
            R(0x0634,0xFEB5,0xFEB6,0xFEB7,0xFEB8),   // sheen
            R(0x0635,0xFEB9,0xFEBA,0xFEBB,0xFEBC),   // sad
            R(0x0636,0xFEBD,0xFEBE,0xFEBF,0xFEC0),   // dad
            R(0x0637,0xFEC1,0xFEC2,0xFEC3,0xFEC4),   // tah
            R(0x0638,0xFEC5,0xFEC6,0xFEC7,0xFEC8),   // zah
            R(0x0639,0xFEC9,0xFECA,0xFECB,0xFECC),   // ain
            R(0x063A,0xFECD,0xFECE,0xFECF,0xFED0),   // ghain
            R(0x0641,0xFED1,0xFED2,0xFED3,0xFED4),   // feh
            R(0x0642,0xFED5,0xFED6,0xFED7,0xFED8),   // qaf
            R(0x0643,0xFED9,0xFEDA,0xFEDB,0xFEDC),   // kaf
            R(0x0644,0xFEDD,0xFEDE,0xFEDF,0xFEE0),   // lam
            R(0x0645,0xFEE1,0xFEE2,0xFEE3,0xFEE4),   // meem
            R(0x0646,0xFEE5,0xFEE6,0xFEE7,0xFEE8),   // noon
            R(0x0647,0xFEE9,0xFEEA,0xFEEB,0xFEEC),   // heh
            R(0x0648,0xFEED,0xFEEE,0,0),             // waw
            R(0x0649,0xFEEF,0xFEF0,0,0),             // alef maksura
            R(0x064A,0xFEF1,0xFEF2,0xFEF3,0xFEF4),   // yeh
        };
        static ushort[] R(params int[] v) { var r = new ushort[v.Length]; for (int i = 0; i < v.Length; i++) r[i] = (ushort)v[i]; return r; }

        static int Find(char ch)
        {
            for (int i = 0; i < T.Length; i++) if (T[i][0] == ch) return i;
            return -1;
        }

        public static bool IsArabic(string s)
        {
            if (s == null) return false;
            foreach (var ch in s) if (ch >= 0x0600 && ch <= 0x06FF) return true;
            return false;
        }

        public static string Shape(string input)
        {
            if (string.IsNullOrEmpty(input) || !IsArabic(input)) return input;
            var clean = new StringBuilder();
            foreach (var ch in input)
            {
                if (ch >= 0x064B && ch <= 0x0652) continue;  // strip harakat
                clean.Append(ch);
            }
            var src = clean.ToString().ToCharArray();
            int n = src.Length;
            var outp = new char[n];

            for (int i = 0; i < n; i++)
            {
                char ch = src[i];
                int idx = Find(ch);
                if (idx < 0) { outp[i] = ch; continue; }

                // lam-alef ligature
                if (ch == 'ل' && i + 1 < n && IsAlef(src[i + 1]))
                {
                    int prevI = i > 0 ? Find(src[i - 1]) : -1;
                    bool prevConn = prevI >= 0 && T[prevI][3] != 0;
                    outp[i] = Ligature(src[i + 1], prevConn);
                    outp[i + 1] = '\0';
                    i++;
                    continue;
                }

                int p = i > 0 ? Find(src[i - 1]) : -1;
                int q = i + 1 < n ? Find(src[i + 1]) : -1;
                bool prev = p >= 0 && T[p][3] != 0 && T[idx][2] != 0;   // prev connects fwd && we have final form
                bool next = T[idx][3] != 0 && q >= 0 && T[q][2] != 0;   // we connect fwd && next has final form

                char f;
                if (prev && next && T[idx][4] != 0) f = (char)T[idx][4];      // medial
                else if (prev) f = (char)T[idx][2];                            // final
                else if (next) f = (char)T[idx][3];                            // initial
                else f = (char)T[idx][1];                                      // isolated
                outp[i] = f;
            }

            var shaped = new StringBuilder();
            foreach (var ch in outp) if (ch != '\0') shaped.Append(ch);
            var arr = shaped.ToString().ToCharArray();
            System.Array.Reverse(arr);
            // keep digit runs left-to-right
            for (int a = 0; a < arr.Length; )
            {
                if ((arr[a] >= '0' && arr[a] <= '9') || arr[a] == '.')
                {
                    int b = a;
                    while (b < arr.Length && ((arr[b] >= '0' && arr[b] <= '9') || arr[b] == '.')) b++;
                    System.Array.Reverse(arr, a, b - a);
                    a = b;
                }
                else a++;
            }
            return new string(arr);
        }

        static bool IsAlef(char ch) { return ch == 'ا' || ch == 'أ' || ch == 'إ' || ch == 'آ'; }
        static char Ligature(char alef, bool prevConn)
        {
            switch (alef)
            {
                case 'آ': return prevConn ? '\uFEF6' : '\uFEF5';
                case 'أ': return prevConn ? '\uFEF8' : '\uFEF7';
                case 'إ': return prevConn ? '\uFEFA' : '\uFEF9';
                default: return prevConn ? '\uFEFC' : '\uFEFB';
            }
        }
    }
}
