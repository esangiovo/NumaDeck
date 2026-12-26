using System;
using System.Collections.Generic;
using System.IO;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal enum FileCategory
    {
        All,
        Video,
        Image,
        Music,
        Installer,
        DiskImage,
        Archive,
        GameData,
        System,
        Other
    }

    /// <summary>
    /// Sorts files into types by their extension.
    /// </summary>
    internal static class FileCategories
    {
        private static readonly Dictionary<string, FileCategory> ByExtension = Build();

        public static readonly FileCategory[] Everything = (FileCategory[])Enum.GetValues(typeof(FileCategory));

        public static FileCategory Of(FileEntry file)
        {
            if (file.IsSystem || SystemFile.Describe(file.Name) != null)
                return FileCategory.System;
            FileCategory category;
            return ByExtension.TryGetValue(Path.GetExtension(file.Name), out category) ? category : FileCategory.Other;
        }

        public static string NameOf(FileCategory category)
        {
            switch (category)
            {
                case FileCategory.All:
                    return T("Every type");
                case FileCategory.Video:
                    return T("Videos");
                case FileCategory.Image:
                    return T("Pictures");
                case FileCategory.Music:
                    return T("Music");
                case FileCategory.Installer:
                    return T("Programs and installers");
                case FileCategory.DiskImage:
                    return T("Disk images");
                case FileCategory.Archive:
                    return T("Compressed files");
                case FileCategory.GameData:
                    return T("Game data");
                case FileCategory.System:
                    return T("System files");
                default:
                    return T("Others");
            }
        }

        private static Dictionary<string, FileCategory> Build()
        {
            var map = new Dictionary<string, FileCategory>(StringComparer.OrdinalIgnoreCase);
            Action<FileCategory, string> add = (category, extensions) =>
            {
                foreach (var x in extensions.Split(' '))
                    map[x] = category;
            };
            add(FileCategory.Video, ".mp4 .mkv .avi .mov .wmv .m4v .webm .flv .ts .mpg .mpeg");
            add(FileCategory.Image, ".jpg .jpeg .png .gif .bmp .tif .tiff .heic .raw .cr2 .nef .arw .dng .psd .webp");
            add(FileCategory.Music, ".mp3 .flac .wav .aac .m4a .ogg .wma");
            add(FileCategory.Installer, ".exe .msi .msix .appx .msixbundle .cab");
            add(FileCategory.DiskImage, ".iso .img .vhd .vhdx .vmdk .qcow2 .wim .esd");
            add(FileCategory.Archive, ".zip .rar .7z .tar .gz .bz2 .xz .zst");
            add(FileCategory.GameData, ".pak .rpf .ucas .utoc .vpk .bnk .forge .bundle .arc .assets .resources");
            return map;
        }
    }
}
