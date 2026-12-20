using YARG.Core;
using YARG.Core.Chart;
using YARG.Core.Song;
using YARG.Menu.DifficultySelect;
using YARG.Player;

namespace YARG.Playlists
{
    /// <summary>
    /// What a song needs to be played in a show. Difficulty Select limits each player's instrument, difficulty and
    /// vocal chart to what every song in the setlist has, and gameplay assumes they exist.
    /// </summary>
    public static class ShowCompatibility
    {
        /// <summary>
        /// Whether every player who isn't sitting out can play <paramref name="song"/> with the part they're on.
        /// </summary>
        public static bool FitsCurrentPlayers(SongEntry song)
        {
            bool checkedVocalChart = false;
            var players = PlayerContainer.Players;
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player.SittingOut)
                {
                    continue;
                }

                var profile = player.Profile;
                var instrument = profile.CurrentInstrument;
                if (!PlayerSelectionRules.SongHasInstrument(song, instrument) ||
                    !PlayerSelectionRules.HasPlayableDifficulty(song, instrument, profile.CurrentDifficulty))
                {
                    return false;
                }

                // Every singer follows the first singer's chart preference, so only that one needs to resolve
                if (!checkedVocalChart &&
                    instrument is Instrument.Vocals or Instrument.Harmony or Instrument.PartyVocals)
                {
                    checkedVocalChart = true;
                    var chart = VocalChartSelector.ForPreference(profile.PartyVocalsChartPreference);
                    if (!VocalChartSelector.TryResolve(song, chart, out _))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
