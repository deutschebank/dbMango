# AFH language

See [documentation](../Rms.Risk.Mango/wwwroot/docs/afh-overview.md).

## Compiling

The language project requires Java and `antlr4-4.13.1-complete.jar` in
`$(SolutionDirectory)tools/Antlr4`. Obtain the jar from the approved GCP
Artifactory. The build reports an error if it is missing; it does not download
the tool automatically.

After ANTLR generation, the build escapes the `object` rule's references in
generated XML comments. This fixes C# documentation diagnostics without
changing the generated parser API.

For the combined dbMango checkout, set `NO_DIRECT_DOWNLOAD=1` so the OSS
projects use the sibling `dbMango` solution directory and its tool jar.
