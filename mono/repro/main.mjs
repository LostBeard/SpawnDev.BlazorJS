import { dotnet } from './_framework/dotnet.js';
let make = dotnet;
if (process.env.VERBOSE) make = make.withEnvironmentVariable('MONO_VERBOSE_METHOD', process.env.VERBOSE);
const { runMain } = await make.create();
process.exit(await runMain());
