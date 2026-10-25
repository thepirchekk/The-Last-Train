namespace LastTrain.EditorTools
{
    static class ProjectPaths
    {
        public const string Root = "Assets/_Project";
        public const string Scenes = Root + "/Scenes";
        public const string Configs = Root + "/Configs";
        public const string Stations = Configs + "/Stations";
        public const string Segments = Configs + "/Segments";
        public const string Monsters = Configs + "/Monsters";
        public const string Routes = Configs + "/Routes";
        public const string Prefabs = Root + "/Prefabs";
        public const string Materials = Root + "/Materials";
        public const string Audio = Root + "/Audio";
        public const string Art = Root + "/Art";
        public const string Xr = "Assets/XR";

        public static readonly string[] AllFolders =
        {
            Root, Scenes, Configs, Stations, Segments, Monsters, Routes, Prefabs, Materials, Audio, Art
        };

        public static string Scene(string name) => $"{Scenes}/{name}.unity";
    }
}
