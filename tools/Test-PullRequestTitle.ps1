[CmdletBinding()]
param([Parameter(Mandatory)][string] $Title)

$ErrorActionPreference = 'Stop'
if ($Title -cnotmatch '^(build|chore|ci|docs|feat|fix|perf|refactor|revert|style|test)(\([^()\r\n]+\))?!?: \S[^\r\n]*$') {
    throw 'Use a Conventional Commit title, e.g. fix: correct dependency detection, feat(rules): add a rule, or feat!: change the API.'
}
