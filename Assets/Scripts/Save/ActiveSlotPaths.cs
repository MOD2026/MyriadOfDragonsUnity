using System.IO;

namespace MyriadOfDragons.Save
{
    /// <summary>CR-278: where the side files of the ACTIVE account slot live (stage_stars.json, achievements.json, the files CloudSaveService syncs besides the profile). The guest slot is the save root itself;
    /// an account slot is its own directory under the slots folder, so signing in as account B never shows account A's stars or medals. Uses only public members of <see cref="AccountSaveSlots"/> and <see cref="SaveSystem"/>.
    /// Read-only: nothing here creates or switches a slot.</summary>
    public static class ActiveSlotPaths
    {
        public static string ActiveSlotDirectory()
        {
            string key = AccountSaveSlots.ActiveSlotKey;
            return string.IsNullOrEmpty(key) ? SaveSystem.RootDirectory : AccountSaveSlots.SlotDirectoryFor(key);
        }

        public static string FileIn(string name) => Path.Combine(ActiveSlotDirectory(), name);
    }
}
