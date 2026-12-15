using System;
using System.Collections.Generic;

namespace Deepshaft.Achievements
{
    /// <summary>Achievements in the save (SCRUM-16): only which ones were claimed; progress is read from the rest of the save.</summary>
    [Serializable]
    public class AchievementData
    {
        public List<string> claimed = new List<string>();
    }
}
