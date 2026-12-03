using System;

namespace SqlSource.DatabaseTests.QueryMethodAllocation;

// Names the queries whose generated methods send the SQL of a hand-written constant: the path of their linked file,
// from this project's folder as the .csproj links it, and every query whose generated method a test measures against
// a hand-written method that sends the constant.  AllocationSqlTests of tests/SqlSource.Repository.Tests reads it from
// the source and holds the constant to the text that the generator keeps of each query, so nothing reads it at run
// time.
[AttributeUsage(AttributeTargets.Field)]
internal sealed class SqlOfAttribute(string path, params string[] queries) : Attribute
{
    public string Path { get; } = path;

    public string[] Queries { get; } = queries;
}
