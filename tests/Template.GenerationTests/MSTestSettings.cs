// A test mostly waits for a process that uses a single core. Whatever shares a file or folder with another test needs
// [DoNotParallelize], and so does everything that compiles an app.
[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]
