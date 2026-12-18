using Microsoft.VisualStudio.TestTools.UnitTesting;

// Each test uses its own temp folder, so they can run side by side.
[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]
