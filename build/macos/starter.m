// The universal bundle's executable: loads the .NET runtime and runs the app's assembly.
//
// It replaces the one from Uno.Sdk.Extras, which can't start .NET 11. That runtime looks for System.Private.CoreLib.dll
// only beside libcoreclr.dylib, or in the folder the starter names. A universal bundle has two of them, in
// Contents/Resources/.arm64 and .x64, so the starter has to name the right one. Uno's doesn't, and the app quits at once.
//
// package-app-store.sh compiles it once per architecture and defines ARCHITECTURE as "arm64" or "x64".
#import <Foundation/Foundation.h>

// The .NET SDK ships no headers for these. They're from coreclrhost.h and host_runtime_contract.h in dotnet/runtime.
extern int coreclr_initialize(const char *exePath, const char *appDomainFriendlyName, int propertyCount,
                              const char **propertyKeys, const char **propertyValues, void **hostHandle, unsigned int *domainId);
extern int coreclr_execute_assembly(void *hostHandle, unsigned int domainId, int argc, const char **argv,
                                    const char *managedAssemblyPath, unsigned int *exitCode);

struct host_runtime_contract
{
    size_t size;
    void *context;
    size_t (*get_runtime_property)(const char *key, char *value, size_t valueSize, void *context);
    void *unusedCallbacks[4];
};

// Returns the length with the terminating null, or -1 for a property the starter doesn't have.
static size_t get_runtime_property(const char *key, char *value, size_t valueSize, void *coreLibFolder)
{
    return strcmp(key, "SYSTEM_CORELIB_DIRECTORY") == 0 ? strlcpy(value, coreLibFolder, valueSize) + 1 : (size_t)-1;
}

static NSArray<NSString *> *assemblies_in(NSString *folder)
{
    NSArray<NSString *> *files = [[NSFileManager defaultManager] contentsOfDirectoryAtPath:folder error:nil];
    return [folder stringsByAppendingPaths:[files pathsMatchingExtensions:@[@"dll"]]];
}

int main(int argc, const char *argv[])
{
    @autoreleasepool {
        NSBundle *bundle = [NSBundle mainBundle];
        NSString *shared = bundle.resourcePath;
        NSString *own = [shared stringByAppendingPathComponent:@"." ARCHITECTURE];
        NSArray<NSString *> *assemblies = [assemblies_in(shared) arrayByAddingObjectsFromArray:assemblies_in(own)];

        // The runtime keeps using the contract and its folder, so neither may go away.
        static struct host_runtime_contract contract = { .size = sizeof(contract), .get_runtime_property = get_runtime_property };
        contract.context = strdup(own.fileSystemRepresentation);
        NSString *contractAddress = [NSString stringWithFormat:@"%p", (void *)&contract];

        const char *keys[] = { "APP_CONTEXT_BASE_DIRECTORY", "APP_PATHS", "TRUSTED_PLATFORM_ASSEMBLIES", "RUNTIME_IDENTIFIER", "HOST_RUNTIME_CONTRACT" };
        const char *values[] = { shared.UTF8String, shared.UTF8String, [assemblies componentsJoinedByString:@":"].UTF8String, "osx-" ARCHITECTURE, contractAddress.UTF8String };

        void *host;
        unsigned int domain;
        int error = coreclr_initialize(bundle.executablePath.UTF8String, "app", sizeof(keys) / sizeof(keys[0]), keys, values, &host, &domain);
        if (error != 0) {
            fprintf(stderr, "The .NET runtime didn't start: 0x%08x\n", error);
            return 1;
        }

        // The app's assembly has the executable's name. The merge puts it in one place or the other.
        NSString *name = [bundle.executablePath.lastPathComponent stringByAppendingPathExtension:@"dll"];
        NSString *app = [own stringByAppendingPathComponent:name];
        if (![[NSFileManager defaultManager] fileExistsAtPath:app]) {
            app = [shared stringByAppendingPathComponent:name];
        }

        unsigned int exitCode = 0;
        error = coreclr_execute_assembly(host, domain, argc - 1, argv + 1, app.fileSystemRepresentation, &exitCode);
        if (error != 0) {
            fprintf(stderr, "The app didn't run: 0x%08x\n", error);
            return 1;
        }
        return (int)exitCode;
    }
}
