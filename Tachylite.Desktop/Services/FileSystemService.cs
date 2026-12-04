using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Tachylite.Core.Models;
using Tachylite.Core.Services;

namespace Tachylite.Desktop.Services;

public class FileSystemService : IFileSystemService
{
    const string newFileMessage = 
    """
    # Hello!

    ### Welcome to Tachylite, the new home for all of your TTRPG stuff!
    """;

    public static string GetConfigurationDirectoryPath()
    {
        string configurationDirectoryPath = "";

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            configurationDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tachylite");
        } else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            // I am currently unable to verify that this works, so I need to test it later.
            configurationDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "tachylite");
        } else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            // I am currently unable to verify that this works, so I need to test it later.
            configurationDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library/Application Support", "Tachylite");
        }

        return configurationDirectoryPath;
    }

    public FileType GetFileType(string path)
    {
        Regex validFileExtensions = new(@"^.*(\.md|\.pdf|\.json)$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        Match fileMatch = validFileExtensions.Match(path);

        return fileMatch.Groups[fileMatch.Groups.Count-1].Value.ToLower() switch
        {
            ".md" => FileType.MD,
            ".pdf" => FileType.PDF,
            ".json" => FileType.JSON,
            _ => FileType.UNKNOWN,
        };
    }

    public bool UserConfigurationDirectoryExists()
    {
        bool existsAndContainsItems = Directory.Exists(GetConfigurationDirectoryPath()) && 
            Directory.Exists(Path.Combine(GetConfigurationDirectoryPath(), "shared")) &&
            Directory.Exists(Path.Combine(GetConfigurationDirectoryPath(), "backups")) &&
            File.Exists(Path.Combine(GetConfigurationDirectoryPath(), "recents.json")) &&
            File.Exists(Path.Combine(GetConfigurationDirectoryPath(), "templates.json")) &&
            File.Exists(Path.Combine(GetConfigurationDirectoryPath(), "settings.json")) &&
            File.Exists(Path.Combine(GetConfigurationDirectoryPath(), "history.json"));

        return existsAndContainsItems;
    }

    public void InitializeUserConfigurationDirectory()
    {
        string configurationDirectoryPath = GetConfigurationDirectoryPath();
        
        Directory.CreateDirectory(configurationDirectoryPath);
        Directory.CreateDirectory(Path.Combine(configurationDirectoryPath, "shared"));
        Directory.CreateDirectory(Path.Combine(configurationDirectoryPath, "backups"));
        File.WriteAllText(Path.Combine(configurationDirectoryPath, "settings.json"), "{}");
        File.WriteAllText(Path.Combine(configurationDirectoryPath, "recents.json"), "{\"Recents\":[]}");
        File.WriteAllText(Path.Combine(configurationDirectoryPath, "templates.json"), "{\"Templates\":[]}");
        File.WriteAllText(Path.Combine(configurationDirectoryPath, "history.json"), "{\"History\":{}}");
    }

    public bool IsValidChest(string path)
    {
        return Path.Exists(path) && Path.Exists(Path.Combine(path, ".chest"));
    }

    public void CreateNewChest(string name, string path, TemplateModel? template)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        string chestPath = Path.Combine(path, name);
        Directory.CreateDirectory(chestPath);
        Directory.CreateDirectory(Path.Combine(chestPath, ".chest"));
        Directory.CreateDirectory(Path.Combine(chestPath, ".chest", "backups"));
        File.WriteAllText(Path.Combine(chestPath, ".chest", "history.json"), "{\"Templates\":[]}");
        File.WriteAllText(Path.Combine(chestPath, "Hello.md"), newFileMessage);

        CopySharedFolderToChest(Path.Combine(GetConfigurationDirectoryPath(), "shared"), Path.Combine(chestPath, ".chest"));

        if (template != null) WriteFolderModelStructure(chestPath, null, template.Root);
    }

    private void CopySharedFolderToChest(string sharedDirectory, string chestPath)
    {
        string[] contents = GetFolderContents(sharedDirectory, false).Item1;
        foreach(var item in contents)
        {
            if (Directory.Exists(item)) Directory.CreateDirectory(Path.Combine(chestPath, Path.GetRelativePath(sharedDirectory, item)));
            else File.Copy(item, Path.Combine(chestPath, Path.Combine(chestPath, Path.GetRelativePath(sharedDirectory, item))));
        }
    }

    public void AddRecent(string path)
    {
        if (path.Contains('\\')) path = path.Replace('\\', Path.DirectorySeparatorChar);
        if (path.Contains('/')) path = path.Replace('/', Path.DirectorySeparatorChar);
        path = Path.GetFullPath(path);
        RecentFileList recents = new()
        {
            Recents = GetRecents()
        };
        if (recents.Recents.Length < 1)
        {
            recents.Recents = [path];
        }
        else
        {
            Stack<string> trackedRecents = [];
            
            for (int i = recents.Recents.Length - 1; i >= 0; i--)
            {
                if (!trackedRecents.Contains(recents.Recents[i]) && !recents.Recents[i].Equals(path) && recents.Recents[i] != null)
                {
                    trackedRecents.Push(recents.Recents[i]);
                }
            } 
            trackedRecents.Push(path);
            recents.Recents = [..trackedRecents];
        }

        string newRecentsContent = JsonSerializer.Serialize(recents);
        File.WriteAllText(Path.Combine(GetConfigurationDirectoryPath(), "recents.json"), newRecentsContent);
    }

    public string[] GetRecents()
    {
        string recentsFileContent = File.ReadAllText(Path.Combine(GetConfigurationDirectoryPath(), "recents.json"));
        RecentFileList recents = JsonSerializer.Deserialize<RecentFileList>(recentsFileContent) ?? new();

        return recents.Recents;
    }

    public void PopRecent()
    {
        string[] recents = GetRecents();
        string[] newRecents = new string[recents.Length - 1];
        for (int i = 0; i < recents.Length - 1; i++)
        {
            newRecents[i] = recents[i + 1];
        }
        RecentFileList newRecentsModel = new() { Recents = newRecents };
        string newRecentsContent = JsonSerializer.Serialize(newRecentsModel);
        File.WriteAllText(Path.Combine(GetConfigurationDirectoryPath(), "recents.json"), newRecentsContent);
    }

    public void RemoveRecent(string recentPath)
    {
        if (!IsValidChest(recentPath)) throw new IOException("Path supplied does not point to a valid chest.");

        List<string> recents = [..GetRecents()];
        recents.Remove(recentPath);

        string newRecentsContent = JsonSerializer.Serialize(new RecentFileList() { Recents = [.. recents] });
        File.WriteAllText(Path.Combine(GetConfigurationDirectoryPath(), "recents.json"), newRecentsContent);
    }

    public void CreateChestSubfolder(string chestPath, string? subfolder, string name)
    {
        if (!IsValidChest(chestPath)) return;

        string createPath = chestPath;
        if (!string.IsNullOrWhiteSpace(subfolder) && Path.Exists(Path.Combine(chestPath, subfolder))) createPath = Path.Combine(chestPath, subfolder);

        if (Path.Exists(Path.Combine(createPath, name))) return;

        Directory.CreateDirectory(Path.Combine(createPath, name));
    }

    public void CreateMarkdownFile(string chestPath, string? subfolder, string name)
    {
        if (!IsValidChest(chestPath)) return;

        string createPath = chestPath;
        if (!string.IsNullOrWhiteSpace(subfolder) && Path.Exists(Path.Combine(chestPath, subfolder))) createPath = Path.Combine(chestPath, subfolder);

        if (!name.Contains(".md")) name += ".md";

        if (Path.Exists(Path.Combine(createPath, name))) return;

        File.WriteAllText(Path.Combine(createPath, name), "");
    }

    public void ImportPdfFile(string chestPath, string? subfolder, string existingPdfPath)
    {
        if (!IsValidChest(chestPath) || !Path.Exists(existingPdfPath)) return;
        if (GetFileType(existingPdfPath) != FileType.PDF) return;

        string destinationPath = chestPath;
        if (!string.IsNullOrWhiteSpace(subfolder) && Path.Exists(Path.Combine(chestPath, subfolder))) destinationPath = Path.Combine(chestPath, subfolder);
        destinationPath = Path.Combine(destinationPath, Path.GetFileName(existingPdfPath));

        if (Path.Exists(Path.Combine(destinationPath))) return;

        File.Copy(existingPdfPath, destinationPath);
    }

    public (string[], string[]) GetChestContents(string chestPath)
    {
        if (!IsValidChest(chestPath)) throw new IOException("Path supplied does not point to a valid chest.");
        else return GetFolderContents(chestPath, false);
    }

    public (string[], string[]) GetFolderContents(string path, bool isHidden)
    {
        List<string> folders = [.. Directory.EnumerateDirectories(path)];
        List<string> files = [.. Directory.EnumerateFiles(path)];

        List<string> finalShownList = [];
        List<string> finalHiddenList = [];

        foreach(string folder in folders)
        {
            if (Path.GetFileName(folder).StartsWith('.') || isHidden)
            {
                finalHiddenList.Add(folder);
                (string[], string[]) subContents = GetFolderContents(folder, true);
                if (subContents.Item1.Length > 0) finalHiddenList.AddRange(subContents.Item1);
                if (subContents.Item2.Length > 0) finalHiddenList.AddRange(subContents.Item2);
            }
            else
            {
                finalShownList.Add(folder);
                (string[], string[]) subContents = GetFolderContents(folder, isHidden);
                if (subContents.Item1.Length > 0) finalShownList.AddRange(subContents.Item1);
                if (subContents.Item2.Length > 0) finalHiddenList.AddRange(subContents.Item2);
            }
        }

        if (isHidden)
        {
            finalHiddenList.AddRange(files);
            return ([.. finalShownList], [.. finalHiddenList]);
        }

        foreach(string file in files)
        {
            if (Path.GetFileName(file).StartsWith('.') || isHidden) finalHiddenList.Add(file);
            else finalShownList.Add(file);
        }        

        return ([.. finalShownList], [.. finalHiddenList]);
    }

    public bool UserDocumentsDirectoryExists()
    {
        string documentsDirectoryPath = "";

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            documentsDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Tachylite");
        } else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            // I am currently unable to verify that this works, so I need to test it later.
            documentsDirectoryPath = Path.Combine("~/Documents", "Tachylite");
        } else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            // I am currently unable to verify that this works, so I need to test it later.
            documentsDirectoryPath = Path.Combine("~/Documents", "Tachylite");
        }

        return Path.Exists(documentsDirectoryPath);
    }

    public void CreateUserDocumentsDirectory()
    {
        string documentsDirectoryPath = "";

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            documentsDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Tachylite");
        } else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            // I am currently unable to verify that this works, so I need to test it later.
            documentsDirectoryPath = Path.Combine("~/Documents", "Tachylite");
        } else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            // I am currently unable to verify that this works, so I need to test it later.
            documentsDirectoryPath = Path.Combine("~/Documents", "Tachylite");
        }

        Directory.CreateDirectory(documentsDirectoryPath);
    }

    public string GetUserDocumentsDirectory()
    {
        string documentsDirectoryPath = "";

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            documentsDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Tachylite");
        } else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            // I am currently unable to verify that this works, so I need to test it later.
            documentsDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Tachylite");
        } else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            // I am currently unable to verify that this works, so I need to test it later.
            documentsDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Tachylite");
        }

        return documentsDirectoryPath;
    }

    public string GetMarkdownFileContents(string filePath)
    {
        if (!File.Exists(filePath)) throw new IOException("filePath must point to an existing file");
        return File.ReadAllText(filePath);
    }

    public async Task<string> GetMarkdownFileContentsAsync(string filePath)
    {
        if (!File.Exists(filePath)) throw new IOException("filePath must point to an existing file");

        int maxAttempts = 10;

        for (; maxAttempts >= 0; maxAttempts--)
        {
            try
            {
                return await File.ReadAllTextAsync(filePath);
            }
            catch(IOException)
            {
                if (maxAttempts == 0) throw;
            }
        }

        return "";
    }

    public void CreateUserFileBackup(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath) || !UserConfigurationDirectoryExists()) return;

        string backupFileName = filePath.Replace(Path.DirectorySeparatorChar, '-').Replace(":", "");

        string[] files = [.. Directory.GetFiles(Path.Combine(GetConfigurationDirectoryPath(), "backups")).Where(file => file.Contains(backupFileName))];

        byte fileNumber = (byte)(files.Length + 1);

        for (int i = files.Length; i > 0; i--)
        {
            File.Copy(files[i-1], Path.Combine(GetConfigurationDirectoryPath(), "backups", $"{backupFileName}-{i+1}"), overwrite: true);
            File.Delete(files[i-1]);
        }

        if (fileNumber > 5) File.Delete(Path.Combine(GetConfigurationDirectoryPath(), "backups",$"{backupFileName}-6"));

        File.Copy(filePath, Path.Combine(GetConfigurationDirectoryPath(), "backups", $"{backupFileName}-1"));
    }

    public void CreatePerChestFileBackup(string chestPath, string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath) || !IsValidChest(chestPath)) return;

        string backupFileName = filePath.Replace(Path.DirectorySeparatorChar, '-').Replace(":", "");

        string[] files = [.. Directory.GetFiles(Path.Combine(chestPath, ".chest", "backups")).Where(file => file.Contains(backupFileName))];

        byte fileNumber = (byte)(files.Length + 1);

        for (int i = files.Length; i > 0; i--)
        {
            File.Copy(files[i-1], Path.Combine(chestPath, ".chest", "backups", $"{backupFileName}-{i+1}"), overwrite: true);
            File.Delete(files[i-1]);
        }

        if (fileNumber > 5) File.Delete(Path.Combine(chestPath, ".chest", "backups",$"{backupFileName}-6"));

        File.Copy(filePath, Path.Combine(chestPath, ".chest", "backups", $"{backupFileName}-1"));
    }

    public void SaveMarkdownFile(string filePath, string content)
    {
        if (!File.Exists(filePath)) throw new IOException($"File does not exist.");
        else if (GetFileType(filePath) != FileType.MD) throw new IOException($"File given is not a markdown file.");

        File.WriteAllText(filePath, content);
    }

    public async Task SaveMarkdownFileAsync(string filePath, string content)
    {
        if (!File.Exists(filePath)) throw new IOException($"File does not exist.");
        else if (GetFileType(filePath) != FileType.MD) throw new IOException($"File given is not a markdown file.");

        await File.WriteAllTextAsync(filePath, content);
    }

    public void RenameFile(string filePath, string newName)
    {
        string? newFilePath = Path.GetDirectoryName(filePath);

        if (!File.Exists(filePath)) throw new IOException("File at given path does not exist.");
        else if (string.IsNullOrEmpty(newFilePath)) throw new IOException("The destination path is either null or inaccessible.");
        
        newFilePath = Path.Combine(newFilePath, newName);

        if (File.Exists(newFilePath)) throw new IOException("File exists at destination path already.");

        File.Move(filePath, newFilePath);
    }
    public void RenameFolder(string folderPath, string newName)
    {
        string? newFolderPath = Path.GetDirectoryName(folderPath);

        if (!Directory.Exists(folderPath)) throw new IOException("Folder at the given path does not exist.");
        else if (string.IsNullOrEmpty(newFolderPath)) throw new IOException("The destination path is either null or inaccessible.");
        
        newFolderPath = Path.Combine(newFolderPath, newName);

        if (Directory.Exists(newFolderPath)) throw new IOException("Folder exists at destination path already.");

        Directory.Move(folderPath, newFolderPath);
    }
    public Dictionary<string, TemplateModel> GetTemplates()
    {
        string templatePath = Path.Combine(GetConfigurationDirectoryPath(), "templates.json");
        if (!File.Exists(templatePath)) throw new IOException($"templates.json does not exist. Maybe ${GetConfigurationDirectoryPath()} was not initialized?");

        string templateJson = File.ReadAllText(templatePath);

        TemplateManagerModel templateModels = JsonSerializer.Deserialize<TemplateManagerModel>(templateJson) ?? new([]);

        return templateModels.Templates.ToDictionary(template => template.Name);
    }
    public void CreateTemplate(string chestPath, string templateName)
    {
        if (!Directory.Exists(chestPath) || !IsValidChest(chestPath)) throw new IOException("Chest is missing or invalid.");

        Dictionary<string,TemplateModel> existingTemplates = GetTemplates();

        if (existingTemplates.ContainsKey(templateName)) throw new ArgumentException("Given templateName cannot be the name of an existing template.");
        
        TemplateModel newTemplate = new(templateName, CreateFolderModel(chestPath, "."));

        existingTemplates.Add(templateName, newTemplate);

        string newTemplateJson = JsonSerializer.Serialize(new TemplateManagerModel([..existingTemplates.Values]));
        File.WriteAllText(Path.Combine(GetConfigurationDirectoryPath(), "templates.json"), newTemplateJson);
    }
    public void WriteFolderModelStructure(string chestPath, string? subPath, FolderModel folder)
    {
        if (string.IsNullOrWhiteSpace(chestPath)) throw new ArgumentException("chestPath cannot be null or whitespace.");
        else if (subPath?.IsWhiteSpace() == true) throw new ArgumentException("subPath cannot contain only whitespace.");
        else if (subPath?.Contains("..") == true) throw new ArgumentException("Subpath cannot escape to parent path.");

        string createPath = chestPath;
        if (!string.IsNullOrWhiteSpace(subPath)) createPath = Path.Combine(createPath, subPath);
        foreach (var folderModel in folder.SubFolders)
        {
            if (string.IsNullOrWhiteSpace(folderModel.Name) || folderModel.Name.Contains("..")) continue;
            Directory.CreateDirectory(Path.Combine(createPath, folderModel.Name));
            WriteFolderModelStructure(chestPath, Path.Combine(subPath ?? "", folderModel.Name), folderModel);
        }

        foreach (var fileModel in folder.Files)
        {
            File.WriteAllBytes(Path.Combine(createPath, fileModel.Name), fileModel.Contents);
        }
    }
    public FolderModel CreateFolderModel(string path, string folderName)
    {
        List<FolderModel> subFolders = [];
        List<FileModel> files = [];
        foreach(var folder in Directory.EnumerateDirectories(path))
        {
            subFolders.Add(CreateFolderModel(folder, Path.GetFileName(folder)));
        }
        foreach(var file in Directory.EnumerateFiles(path)) files.Add(new FileModel(Path.GetFileName(file), File.ReadAllBytes(file)));

        return new FolderModel(folderName, [..subFolders], [..files]);
    }
    public byte[] ReadPdfData(string pdfPath)
    {
        if (!File.Exists(pdfPath)) throw new IOException("File does not exist.");
        else if (GetFileType(pdfPath) != FileType.PDF) throw new IOException("File is not a PDF.");

        return File.ReadAllBytes(pdfPath);
    }
    public void WritePdfData(string pdfPath, byte[] pdfData)
    {
        File.WriteAllBytes(pdfPath, pdfData);
    }

    public void CopyFile(string chestPath, string destinationPath, string filePath)
    {

        if (Path.GetRelativePath(chestPath, destinationPath).StartsWith("..")) throw new IOException("Destination not within chest path");
        if (Path.GetRelativePath(chestPath, filePath).StartsWith("..")) throw new IOException("File not within chest path");
        if (!Directory.Exists(chestPath) || !Directory.Exists(destinationPath)) throw new IOException("A required folder does not exist");
        if (!File.Exists(filePath)) throw new IOException("A required file does not exist"); 

        string newFilePath = Path.Combine(destinationPath, Path.GetFileName(filePath));

        if (string.Equals(Path.GetFullPath(filePath), Path.GetFullPath(newFilePath)))
        {
            string fileName = Path.GetFileNameWithoutExtension(filePath);
            string fileExtension = Path.GetExtension(filePath);

            if (!destinationPath.EndsWith(Path.DirectorySeparatorChar) || 
                !destinationPath.EndsWith(Path.AltDirectorySeparatorChar)) destinationPath += Path.DirectorySeparatorChar;

            for (int i = 1; File.Exists(newFilePath); i++)
            {
                newFilePath = $"{destinationPath}{fileName} {i}{fileExtension}";
            }
        }

        File.Copy(filePath, newFilePath);
    }
    public void CopyFolder(string chestPath, string destinationPath, string folderPath)
    {
        if (Path.GetRelativePath(chestPath, destinationPath).StartsWith("..")) throw new IOException("Destination not within chest path");
        if (Path.GetRelativePath(chestPath, folderPath).StartsWith("..")) throw new IOException("Folder not within chest path");
        if (!Directory.Exists(chestPath) || !Directory.Exists(destinationPath) || !Directory.Exists(folderPath)) throw new IOException("A required folder does not exist");

        string newFolderPath = Path.Combine(destinationPath, Path.GetFileName(folderPath));

        if (string.Equals(Path.GetFullPath(folderPath), Path.GetFullPath(newFolderPath)))
        {
            string folderName = Path.GetFileNameWithoutExtension(folderPath);

            if (!destinationPath.EndsWith(Path.DirectorySeparatorChar) || 
                !destinationPath.EndsWith(Path.AltDirectorySeparatorChar)) destinationPath += Path.DirectorySeparatorChar;

            for (int i = 1; Directory.Exists(newFolderPath); i++)
            {
                newFolderPath = $"{destinationPath}{folderName} {i}";
            }
        }

        CopyDirectory(folderPath, newFolderPath);
    }

    // Generated By OpenCode's Big Pickle
    public static void CopyDirectory(string sourceDir, string destDir, bool overwrite = false)
    {
        sourceDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sourceDir));
        destDir   = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destDir));

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint // skip symlinks/junctions
        };

        // Materialize first: if dest were inside source, creating dirs during
        // enumeration would cause the new files to be enumerated too.
        var dirs  = Directory.EnumerateDirectories(sourceDir, "*", options).ToList();
        var files = Directory.EnumerateFiles(sourceDir, "*", options).ToList();

        foreach (string dir in dirs)
        {
            string rel = Path.GetRelativePath(sourceDir, dir);
            Directory.CreateDirectory(Path.Combine(destDir, rel));
        }

        foreach (string file in files)
        {
            string rel = Path.GetRelativePath(sourceDir, file);
            string target = Path.Combine(destDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(file, target, overwrite);
        }
    }

    public string GetPdfConfigurationFileName(string chestPath, string documentPath)
    {
        if (!IsValidChest(chestPath)) throw new IOException("No chest exists at given path");
        else if (!File.Exists(documentPath)) throw new IOException("The given file does not exist");
        else if (GetFileType(documentPath) != FileType.PDF) throw new IOException("The given file is not a PDF document.");
        else if (!Path.IsPathFullyQualified(documentPath)) throw new IOException("Document path is not fully qualified.");
        else if (Path.GetRelativePath(chestPath, documentPath).StartsWith("..") || 
                Path.GetPathRoot(chestPath) != Path.GetPathRoot(documentPath)) throw new IOException("The given file is not inside of a chest.");

        string pdfConfigFilePath = Path.GetRelativePath(chestPath, documentPath)
                                    .Replace(Path.DirectorySeparatorChar, '.')
                                    .Replace(Path.AltDirectorySeparatorChar, '.')
                                    .Replace("..", "") + ".json";

        return pdfConfigFilePath.StartsWith('.') ? pdfConfigFilePath : '.' + pdfConfigFilePath;
    }
    public string GetPdfConfigurationFilePath(string chestPath, string documentPath)
    {
        if (!IsValidChest(chestPath)) throw new IOException("No chest exists at given path");
        else if (!File.Exists(documentPath)) throw new IOException("The given file does not exist");
        else if (GetFileType(documentPath) != FileType.PDF) throw new IOException("The given file is not a PDF document.");
        else if (!Path.IsPathFullyQualified(documentPath)) throw new IOException("Document path is not fully qualified.");
        else if (Path.GetRelativePath(chestPath, documentPath).StartsWith("..") || 
                Path.GetPathRoot(chestPath) != Path.GetPathRoot(documentPath)) throw new IOException("The given file is not inside of a chest.");

        return Path.Combine(Path.GetDirectoryName(documentPath), GetPdfConfigurationFileName(chestPath, documentPath));
    }
    public PdfDocumentConfigurationModel CreatePdfConfigurationModel(string configFilePath)
    {
        if (!File.Exists(configFilePath)) throw new IOException("File path given does not point to a valid file.");
        else if (!Path.IsPathFullyQualified(configFilePath)) throw new IOException("Path given is not fully qualified.");
        else if (GetFileType(configFilePath) != FileType.JSON) throw new IOException("The path given is not a JSON file.");

        string configFileContents = File.ReadAllText(configFilePath);

        PdfDocumentConfigurationModel configuration = JsonSerializer.Deserialize<PdfDocumentConfigurationModel>(configFileContents) ?? new() { Breakouts = [] };

        // Generated by OpenCode Big Pickle: normalize legacy and null configuration collections.
        configuration.Breakouts ??= [];
        configuration.AutoFillRules ??= [];

        return configuration;
    }
    public void SavePdfConfigurationFile(PdfDocumentConfigurationModel pdfConfigurationModel, string pdfConfigurationFilePath)
    {
        // Generated by OpenCode Big Pickle: normalize collections before serialization.
        pdfConfigurationModel.Breakouts ??= [];
        pdfConfigurationModel.AutoFillRules ??= [];

        string configFileJson = JsonSerializer.Serialize(pdfConfigurationModel);
        File.WriteAllText(pdfConfigurationFilePath, configFileJson);
    }
}
