import { dotnet } from './_framework/dotnet.js';
let make = dotnet;
if (process.env.VERBOSE) make = make.withEnvironmentVariable('MONO_VERBOSE_METHOD', process.env.VERBOSE);
if (process.env.INTERP) make = make.withEnvironmentVariable('MONO_INTERPRETER_OPTIONS', process.env.INTERP);
const { runMain, getConfig } = await make.create();
process.exit(await runMain(getConfig().mainAssemblyName, []));
