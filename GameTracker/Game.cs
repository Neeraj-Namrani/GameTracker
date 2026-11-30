using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace GameTracker
{
    internal class Game : INotifyPropertyChanged
    {
        private string name = "";
        private string description = "";
        private string platform = "";
        private string executablePath = "";
        private string launchTarget = "";
        private string artworkPath = "";
        private double playTimeHours;
        private DateTime? lastPlayedDate;
        private bool isRunning;

        public string Name
        {
            get => name;
            set => SetField(ref name, value);
        }

        public string Description
        {
            get => description;
            set => SetField(ref description, value);
        }

        /// <summary>
        /// The store or launcher the game came from, for example "Steam".
        /// </summary>
        public string Platform
        {
            get => platform;
            set => SetField(ref platform, value);
        }

        /// <summary>
        /// Used to detect whether the game is currently running. This can be
        /// an executable or an installation folder.
        /// </summary>
        public string ExecutablePath
        {
            get => executablePath;
            set => SetField(ref executablePath, value);
        }

        /// <summary>
        /// What the Launch button starts. This may be a URI such as
        /// steam://rungameid/730 or an executable path. Falls back to
        /// <see cref="ExecutablePath"/> when empty.
        /// </summary>
        public string LaunchTarget
        {
            get => launchTarget;
            set => SetField(ref launchTarget, value);
        }

        public string ArtworkPath
        {
            get => artworkPath;
            set => SetField(ref artworkPath, value);
        }

        public double PlayTimeHours
        {
            get => playTimeHours;
            set
            {
                if (Math.Abs(playTimeHours - value) < 0.0000001)
                    return;

                playTimeHours = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(FormattedPlayTime));
            }
        }

        public DateTime? LastPlayedDate
        {
            get => lastPlayedDate;
            set
            {
                if (lastPlayedDate == value)
                    return;

                lastPlayedDate = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(LastPlayed));
            }
        }

        [JsonIgnore]
        public string LastPlayed => lastPlayedDate is DateTime date
            ? date.ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture)
            : "Never";

        public bool IsRunning
        {
            get => isRunning;
            set => SetField(ref isRunning, value);
        }

        [JsonIgnore]
        public string FormattedPlayTime
        {
            get
            {
                if (PlayTimeHours <= 0)
                    return "0m";

                TimeSpan time = TimeSpan.FromHours(PlayTimeHours);

                if (time.TotalHours >= 1)
                    return $"{(int)time.TotalHours}h {time.Minutes}m";

                if (time.TotalMinutes >= 1)
                    return $"{time.Minutes}m";

                return "<1m";
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(
            [CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }

        private void SetField<T>(
            ref T field,
            T value,
            [CallerMemberName] string? propertyName = null)
        {
            if (Equals(field, value))
                return;

            field = value;
            OnPropertyChanged(propertyName);
        }
    }
}
