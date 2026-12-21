using System.Linq;
using Xunit;

namespace ShipbreakerVR.Tests
{
    // The mod's texts in more languages (Lang).
    public class LangTests
    {
        private static System.Collections.Generic.Dictionary<string, string> File(string code)
        {
            using (var stream = typeof(Lang).Assembly.GetManifestResourceStream("Lang/" + code + ".txt"))
            {
                Assert.NotNull(stream);
                return Lang.Lines(new System.IO.StreamReader(stream, System.Text.Encoding.UTF8).ReadToEnd());
            }
        }

        // Every language has the same texts, none empty, with the same values in them.
        [Fact]
        public void EveryLanguageHasEveryText()
        {
            var first = File(Lang.Codes[0]);
            Assert.True(first.Count > 250);
            foreach (var code in Lang.Codes)
            {
                var lines = File(code);
                Assert.Equal(first.Keys.OrderBy(k => k), lines.Keys.OrderBy(k => k));
                foreach (var pair in lines)
                {
                    Assert.False(string.IsNullOrWhiteSpace(pair.Value), $"{code}: '{pair.Key}'");
                    Assert.Equal(pair.Key.Contains("{0}"), pair.Value.Contains("{0}"));
                }
            }
        }

        [Fact]
        public void LinesKeepTheirBreaksAndLeaveOutComments()
        {
            var lines = Lang.Lines("# a comment\r\nOne\tUn\r\nTwo lines\\nhere\tDeux lignes\\nici\n\nbroken line\n");
            Assert.Equal(2, lines.Count);
            Assert.Equal("Un", lines["One"]);
            Assert.Equal("Deux lignes\nici", lines["Two lines\nhere"]);
        }

        [Fact]
        public void ATextWithValuesIsFoundByItsPattern()
        {
            var m = Lang.Pattern("LYNX allows at most {0} active demo charges.").Match("LYNX allows at most 6 active demo charges.");
            Assert.True(m.Success);
            Assert.Equal("6", m.Groups[1].Value);
            Assert.DoesNotMatch(Lang.Pattern("Like {0} or the stick."), "Like F4 or the stick. More");
        }

        // The hint shows only the choice set, also in French (a space before the colon) and Chinese (a full-width one).
        [Fact]
        public void OnlyTheChoiceSetIsToldInOtherLanguages()
        {
            var fr = "Ce qui se passe. Standard : comme dans le jeu. Réaliste : pas de frein.";
            Assert.Equal("Réaliste : pas de frein.", OptionHint.Active(fr, new[] { "Standard", "Réaliste" }, 1));
            var zh = "停止推进后会发生什么。标准：与游戏相同。真实：没有自动制动。";
            Assert.Equal("真实：没有自动制动。", OptionHint.Active(zh, new[] { "标准", "真实" }, 1));
            Assert.Equal("标准：与游戏相同。", OptionHint.Active(zh, new[] { "标准", "真实" }, 0));
            var zhVtol = "VTOL：按住左扳机。射击：左摇杆推进。";
            Assert.Equal("射击：左摇杆推进。", OptionHint.Active(zhVtol, new[] { "VTOL（扳机）", "射击（摇杆）" }, 1));
        }
    }
}
