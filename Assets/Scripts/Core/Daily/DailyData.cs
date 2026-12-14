using System;
using System.Collections.Generic;

namespace Deepshaft.Daily
{
    /// <summary>The login calendar and daily missions in the save (SCRUM-16). Changed through <see cref="DailyService"/>.</summary>
    [Serializable]
    public class DailyData
    {
        /// <summary>Calendar gifts claimed in total. The next gift is day (this % length) + 1.</summary>
        public int calendarDaysClaimed;

        /// <summary>Local date of the last calendar claim, "yyyy-MM-dd", or "" if never.</summary>
        public string lastCalendarDay = "";

        /// <summary>Local date the current missions are for, "yyyy-MM-dd", or "" before the first set.</summary>
        public string missionsDay = "";

        public List<MissionProgress> missions = new List<MissionProgress>();
    }

    /// <summary>One of today's missions.</summary>
    [Serializable]
    public class MissionProgress
    {
        public string id = "";
        public int progress;
        public bool claimed;
    }
}
