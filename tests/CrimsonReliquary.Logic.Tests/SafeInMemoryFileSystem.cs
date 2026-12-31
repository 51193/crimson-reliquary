using System.Collections.Generic;
using System.Linq;
using Origo.Core.Abstractions.FileSystem;
using Origo.Testing;

namespace CrimsonReliquary.Logic.Tests;

internal sealed class SafeInMemoryFileSystem : IFileSystem
{
    private readonly InMemoryFileSystem _inner = new();

    public void SeedFile(string path, string content) => _inner.SeedFile(path, content);
    public bool FileExists(string path) => _inner.FileExists(path);
    public bool DirectoryExists(string path) => _inner.DirectoryExists(path);
    public string ReadAllText(string path) => _inner.ReadAllText(path);
    public void WriteAllText(string path, string content, bool overwrite) => _inner.WriteAllText(path, content, overwrite);
    public void Copy(string sourcePath, string destinationPath, bool overwrite) => _inner.Copy(sourcePath, destinationPath, overwrite);
    public IEnumerable<string> EnumerateFiles(string directoryPath, string searchPattern, bool recursive) =>
        _inner.EnumerateFiles(directoryPath, searchPattern, recursive).ToArray();
    public void CreateDirectory(string directoryPath) => _inner.CreateDirectory(directoryPath);
    public void Delete(string path) => _inner.Delete(path);
    public string CombinePath(string basePath, string relativePath) => _inner.CombinePath(basePath, relativePath);
    public string GetParentDirectory(string path) => _inner.GetParentDirectory(path);
    public IEnumerable<string> EnumerateDirectories(string directoryPath) =>
        _inner.EnumerateDirectories(directoryPath).ToArray();
    public void Rename(string sourcePath, string destinationPath) => _inner.Rename(sourcePath, destinationPath);
    public void DeleteDirectory(string directoryPath) => _inner.DeleteDirectory(directoryPath);
}
