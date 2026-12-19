using System;
using System.Collections.Generic;

namespace ColorlessOdyssey
{
    /// <summary>Content and description of a mod to upload on the Steam Workshop.</summary>
    public class ModWorkshopRequest
    {
        /// <summary>Id of the Workshop item to update, 0 to create a new item.</summary>
        public ulong WorkshopId;
        public string Title;
        public string Description;
        /// <summary>Steam visibility: 0 public, 1 friends only, 2 private, 3 unlisted.</summary>
        public int Visibility;
        public List<string> Tags = new ();
        public string ChangeNote;
        /// <summary>Folder of the exported mod, uploaded as it is.</summary>
        public string ContentFolder;
        /// <summary>Preview image of the item, null for none.</summary>
        public string PreviewPath;
        /// <summary>Called with the id of the item once it is created, before the upload.</summary>
        public Action<ulong> OnItemCreated;
    }

    /// <summary>
    /// Link between the ModData (game scripts, without Steam) and the Workshop publisher of the editor, only compiled when
    /// Steamworks.NET is in the project.
    /// </summary>
    public static class ModWorkshop
    {
        /// <summary>Uploads a mod, null when Steamworks.NET is missing.</summary>
        public static Action<ModWorkshopRequest> Publisher;
    }
}
