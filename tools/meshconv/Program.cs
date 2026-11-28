using System;
using System.IO;
using System.Linq;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.MappingsProvider.Usmap;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;
using CUE4Parse_Conversion.Dto;
using CUE4Parse_Conversion.Formats.Meshes;
using CUE4Parse_Conversion.Options;

class Program
{
    static void Main(string[] args)
    {
        string assetPath = args.Length > 0 ? args[0] : "HT/Content/Characters/Player/057_Akane_fashion3/player_057_Akane_fashion3_skin";
        string outputDir = args.Length > 1 ? args[1] : @"D:\project\mod\work\psk";
        string modDir = args.Length > 2 ? args[2] : null;
        string paksDir = @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks";
        var versions = new VersionContainer(EGame.GAME_UE5_6);

        DefaultFileProvider provider = modDir != null
            ? new DefaultFileProvider(new DirectoryInfo(modDir), new[] { new DirectoryInfo(paksDir) }, SearchOption.TopDirectoryOnly, false, versions)
            : new DefaultFileProvider(paksDir, SearchOption.TopDirectoryOnly, true, versions);
        provider.MappingsContainer = new FileUsmapTypeMappingsProvider(@"D:\project\mod\work\NTE_v1.3.usmap");
        provider.Initialize();
        provider.SubmitKey(new FGuid(), new FAesKey("0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7"));

        var package = provider.LoadPackage(assetPath);
        var mesh = package.GetExports().OfType<USkeletalMesh>().FirstOrDefault()
                   ?? throw new InvalidDataException("Package does not contain a USkeletalMesh: " + assetPath);
        Console.WriteLine($"mesh={mesh.Name} path={assetPath} lods={mesh.LODModels?.Length} materials={mesh.SkeletalMaterials?.Length} morphs={mesh.MorphTargets?.Length}");
        foreach (var sm in mesh.SkeletalMaterials)
            Console.WriteLine("MATERIAL_SLOT " + sm.MaterialSlotName);

        var options = new ExportOptions(meshFormat: EMeshFormat.ActorX, meshQuality: EMeshQuality.All,
            exportMaterials: false, exportMorphTargets: true, socketFormat: ESocketFormat.Bone);
        using var dto = new SkeletalMeshDto(mesh, options);
        var files = new ActorXMeshFormat().BuildSkeletalMesh(mesh.Name, assetPath, options, dto);
        Directory.CreateDirectory(outputDir);
        foreach (var file in files)
        {
            string suffix = file.NameSuffix ?? "";
            string outPath = Path.Combine(outputDir, mesh.Name + suffix + "." + file.Extension);
            File.WriteAllBytes(outPath, file.Data);
            Console.WriteLine($"EXPORTED {outPath} bytes={file.Data.Length}");
        }
    }
}
