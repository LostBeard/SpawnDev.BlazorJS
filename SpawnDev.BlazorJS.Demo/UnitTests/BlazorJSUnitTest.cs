using Microsoft.JSInterop;
using SpawnDev.Blazor.UnitTesting;
using SpawnDev.BlazorJS.JSObjects;
using File = SpawnDev.BlazorJS.JSObjects.File;

namespace SpawnDev.BlazorJS.Demo.UnitTests
{
    [TestClass]
    public class BlazorJSUnitTest
    {
        BlazorJSRuntime JS;
        public BlazorJSUnitTest(BlazorJSRuntime js)
        {
            JS = js;
        }

        /// <summary>
        /// Regression guard: DOMParser.ParseFromString once passed the input string AS the method name
        /// (Call&lt;Document&gt;(input, mimeType) instead of Call&lt;Document&gt;("parseFromString", input,
        /// mimeType)), throwing "target[name] is not a function" at runtime while compiling clean.
        /// </summary>
        [TestMethod]
        public void DOMParserParseFromStringTest()
        {
            using var parser = new DOMParser();
            using var doc = parser.ParseFromString("<div id=\"blazorjs-domparser-test\">hello dom</div>", "text/html");
            using var el = doc.GetElementById("blazorjs-domparser-test");
            if (el == null) throw new Exception("ParseFromString did not produce a document containing the parsed element");
            if (el.TextContent != "hello dom") throw new Exception($"Expected parsed textContent 'hello dom', got '{el.TextContent}'");
        }

        /// <summary>
        /// Trusted Types wrappers: create a policy, approve an HTML string, confirm the factory recognises the
        /// produced value as TrustedHTML, and parse it via the DOMParser TrustedHTML overload. Also exercises
        /// the options record (a Dictionary with a Callback value) marshalling as <c>{ createHTML: fn }</c>.
        /// Chrome exposes <c>window.trustedTypes</c> even without CSP enforcement, so this runs the real path.
        /// </summary>
        [TestMethod]
        public void TrustedTypesPolicyParsesHtmlTest()
        {
            using var factory = JS.Get<TrustedTypePolicyFactory?>("trustedTypes");
            if (factory == null) return; // browser without Trusted Types support - nothing to verify
            using var createHtml = Callback.Create<string, string>(s => s);
            using var policy = factory.CreatePolicy("spawndev-blazorjs-test",
                new TrustedTypePolicyOptions { CreateHTML = createHtml });
            using var trusted = policy.CreateHTML("<b id=\"tt-b\">hi <i id=\"tt-i\">there</i></b>");
            if (!factory.IsHTML(trusted)) throw new Exception("factory did not recognise the produced value as TrustedHTML");
            using var parser = new DOMParser();
            using var doc = parser.ParseFromString(trusted, "text/html");
            using var b = doc.GetElementById("tt-b");
            if (b == null) throw new Exception("TrustedHTML parse did not produce the expected element");
            using var i = doc.GetElementById("tt-i");
            if (i == null) throw new Exception("TrustedHTML parse did not produce the nested element");
            if (i.TextContent != "there") throw new Exception($"Expected nested text 'there', got '{i.TextContent}'");
        }

        /// <summary>
        /// The specification moved isFallbackAdapter from the adapter to its info: new browsers have it only there, older ones only on the adapter.
        /// </summary>
        [TestMethod]
        public void GPUAdapterIsFallbackAdapterTest()
        {
            foreach (var (json, adapter, info) in new[]
            {
                ("{\"info\":{\"isFallbackAdapter\":true}}", true, true),
                ("{\"info\":{\"isFallbackAdapter\":false}}", false, false),
                ("{\"info\":{},\"isFallbackAdapter\":true}", true, false),
                ("{\"isFallbackAdapter\":true}", true, (bool?)null),
                ("{\"info\":{}}", false, false),
            })
            {
                using var a = JS.Call<GPUAdapter>("JSON.parse", json);
                if (a.IsFallbackAdapter != adapter) throw new Exception($"GPUAdapter.IsFallbackAdapter is {a.IsFallbackAdapter}: {json}");
                if (info == null) continue;
                using var i = a.Info;
                if (i.IsFallbackAdapter != info) throw new Exception($"GPUAdapterInfo.IsFallbackAdapter is {i.IsFallbackAdapter}: {json}");
            }
        }

        /// <summary>
        /// WebGPU spells the member "flipY". The wrapper property was named Flip, so it serialized as "flip", which
        /// copyExternalImageToTexture silently ignores: a requested flip never happened. Both FlipY and the obsolete
        /// Flip alias must reach JavaScript as "flipY", and "flip" must never be written.
        /// </summary>
        [TestMethod]
        public void GPUCopyExternalImageSourceInfoFlipYTest()
        {
            const string key = "_gpuCopyExternalImageSourceInfoFlipYTest";
            using var canvas = new OffscreenCanvas(1, 1);
            try
            {
                JS.Set(key, new GPUCopyExternalImageSourceInfo { Source = canvas, FlipY = true });
                if (JS.Get<bool?>($"{key}.flipY") != true) throw new Exception("FlipY must serialize as the WebGPU member \"flipY\"");
                if (!JS.IsUndefined($"{key}.flip")) throw new Exception("\"flip\" is not a GPUCopyExternalImageSourceInfo member");
#pragma warning disable CS0618 // the obsolete alias must still reach "flipY"
                JS.Set(key, new GPUCopyExternalImageSourceInfo { Source = canvas, Flip = true });
#pragma warning restore CS0618
                if (JS.Get<bool?>($"{key}.flipY") != true) throw new Exception("the obsolete Flip alias must forward to \"flipY\"");
                if (!JS.IsUndefined($"{key}.flip")) throw new Exception("the obsolete Flip alias must not be written as \"flip\"");
            }
            finally
            {
                JS.Delete(key);
            }
        }

        /// <summary>
        /// Optional WebGPU dictionary members must reach JS correctly: GPUExternalTextureDescriptor.ColorSpace was a public
        /// FIELD (never serialized) and GPUSamplerBindingLayout.Type serialized as null when unset (an invalid enum value).
        /// Parallel of the SpawnJS fix (ac3a6ae).
        /// </summary>
        [TestMethod]
        public void WebGPUOptionalMembersTest()
        {
            const string key = "_webGPUOptionalMembersTest";
            try
            {
                JS.Set(key, new GPUSamplerBindingLayout());
                if (!JS.IsUndefined($"{key}.type")) throw new Exception("unset GPUSamplerBindingLayout.type was written (as null)");
                JS.Set(key, new GPUSamplerBindingLayout { Type = "comparison" });
                if (JS.Get<string>($"{key}.type") != "comparison") throw new Exception("GPUSamplerBindingLayout.type lost");
                using var video = new HTMLVideoElement();
                JS.Set(key, new GPUExternalTextureDescriptor { Source = video, ColorSpace = PredefinedColorSpace.DisplayP3 });
                var cs = JS.Get<string?>($"{key}.colorSpace");
                if (cs != "display-p3") throw new Exception($"GPUExternalTextureDescriptor.colorSpace = '{cs}', expected 'display-p3'");
                JS.Set(key, new GPUExternalTextureDescriptor { Source = video });
                if (!JS.IsUndefined($"{key}.colorSpace")) throw new Exception("unset GPUExternalTextureDescriptor.colorSpace was written");
            }
            finally
            {
                JS.Delete(key);
            }
        }

        /// <summary>
        /// PointerEvent.Width / Height are doubles in CSS px (a touch contact is fractional); they were typed int.
        /// Parallel of the SpawnDev.SpawnJS 3.0.2 fix.
        /// </summary>
        [TestMethod]
        public void PointerEventFractionalSizeTest()
        {
            using var e = new PointerEvent(JS.New("PointerEvent", "pointerdown", new { width = 23.5, height = 7.25, pointerId = 7 }));
            if (e.Width != 23.5) throw new Exception($"Width {e.Width}, expected 23.5");
            if (e.Height != 7.25) throw new Exception($"Height {e.Height}, expected 7.25");
            if (e.PointerId != 7) throw new Exception($"PointerId {e.PointerId}, expected 7");
        }

        /// <summary>DataTransfer.Types lists the formats set, in order. Parallel of SpawnDev.SpawnJS 3.0.2.</summary>
        [TestMethod]
        public void DataTransferTypesTest()
        {
            using var dt = new DataTransfer();
            dt.SetData("text/plain", "hello");
            dt.SetData("text/uri-list", "https://example.com/");
            var types = dt.Types;
            if (types.Length != 2 || types[0] != "text/plain" || types[1] != "text/uri-list")
                throw new Exception($"Types [{string.Join(", ", types)}], expected [text/plain, text/uri-list]");
        }

        [TestMethod]
        public void DoubleInfinityTest()
        {
            {
                var sourceValue = double.NaN;
                JS.Set("_sourceValue", (Number)sourceValue);
                double readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("NaN failed");
            }
            {
                var sourceValue = double.NegativeZero;
                JS.Set("_sourceValue", (Number)sourceValue);
                double readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("-0 failed");
            }
            {
                var sourceValue = double.PositiveInfinity;
                JS.Set("_sourceValue", (Number)sourceValue);
                double readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("+inf failed");
            }
            {
                var sourceValue = double.NegativeInfinity;
                JS.Set("_sourceValue", (Number)sourceValue);
                double readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("-inf failed");
            }
        }

        [TestMethod]
        public void FloatInfinityTest()
        {
            {
                var sourceValue = float.NaN;
                JS.Set("_sourceValue", (Number)sourceValue);
                float readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("NaN failed");
            }
            {
                var sourceValue = float.NegativeZero;
                JS.Set("_sourceValue", (Number)sourceValue);
                float readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("-0 failed");
            }
            {
                var sourceValue = float.PositiveInfinity;
                JS.Set("_sourceValue", (Number)sourceValue);
                float readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("+inf failed");
            }
            {
                var sourceValue = float.NegativeInfinity;
                JS.Set("_sourceValue", (Number)sourceValue);
                float readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("-inf failed");
            }
        }

        [TestMethod]
        public void HalfInfinityTest()
        {
            {
                var sourceValue = Half.NaN;
                JS.Set("_sourceValue", (Number)sourceValue);
                Half readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("NaN failed");
            }
            {
                var sourceValue = Half.Zero;
                JS.Set("_sourceValue", (Number)sourceValue);
                Half readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("0 failed");
            }
            {
                var sourceValue = Half.NegativeZero;
                JS.Set("_sourceValue", (Number)sourceValue);
                Half readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("-0 failed");
            }
            {
                var sourceValue = Half.PositiveInfinity;
                JS.Set("_sourceValue", (Number)sourceValue);
                Half readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("+inf failed");
            }
            {
                var sourceValue = Half.NegativeInfinity;
                JS.Set("_sourceValue", (Number)sourceValue);
                Half readbackValue = JS.Get<Number>("_sourceValue");
                if (!BitConverter.GetBytes(sourceValue).SequenceEqual(BitConverter.GetBytes(readbackValue))) throw new Exception("-inf failed");
            }
        }

        [TestMethod]
        public void IJSInProcessObjectReferenceCallbackArgTest()
        {
            using var w = JS.Get<Window>("window");
            var testName = Guid.NewGuid().ToString();
            w.Name = testName;
            using var testAction = Callback.CreateOne((IJSInProcessObjectReference val) =>
            {
                var readName = val.Get<string>("name");
                if (readName != testName) throw new Exception("Unexpected result");
            });
            JS.Set("_actionCallback", testAction);
            // read back in our Action as a Javascript Function reference and call it
            var fn = JS.Get<Function>("_actionCallback");
            fn.CallVoid(null, w);
        }

        [TestMethod]
        public void JSObjectReferenceCallbackArgTest()
        {
            using var w = JS.Get<Window>("window");
            var testName = Guid.NewGuid().ToString();
            w.Name = testName;
            using var testAction = Callback.CreateOne((Window val) =>
            {
                var readName = val.Name;
                if (readName != testName) throw new Exception("Unexpected result");
            });
            JS.Set("_actionCallback", testAction);
            // read back in our Action as a Javascript Function reference and call it
            var fn = JS.Get<Function>("_actionCallback");
            fn.CallVoid(null, w);
        }

        [TestMethod]
        public void ActionConverterSerializationTest()
        {
            int testValue = 42;
            var testAction = new Action<int>((val) =>
            {
                if (val != testValue) throw new Exception("Unexpected result");
                Console.WriteLine($"Callback called: {val}");
            });
            // set a global Javascript var to our Action<int>
            // if this is the first time this action is passed to Javascript a Callback will be created and associated to this Action for use in future serialization
            // the auto created Callback must be disposed by calling the extension method Action.DisposeJS()
            JS.Set("_actionCallback", testAction);
            // read back in our Action as a Javascript Function reference and call it
            var fn = JS.Get<Function>("_actionCallback");
            fn.CallVoid(null, testValue);
            // console output: Callback called: 42
            // dispose the Callback associated with this Action
            testAction.DisposeJS();
        }

        [TestMethod]
        public async Task ActionSetTimeoutTest()
        {
            var tcs = new TaskCompletionSource<bool>();
            var callback = () =>
            {
                tcs.TrySetResult(true);
            };
            JS.CallVoid("setTimeout", callback, 100);
            await tcs.Task;
            callback.DisposeJS();
        }

        [TestMethod]
        public async Task ActionConverterTest()
        {
            int testValue = 42;
            var origAction = new Action<int>((val) =>
            {
                if (val != testValue) throw new Exception("Unexpected result");
                Console.WriteLine($"Callback called: {val}");
            });
            // set a global Javascript var to our Action<int>
            // if this is the first time this Action is passed to Javascript a Callback will be created and associated to this Action for use in future serialization
            // the auto created Callback must be disposed by calling the extension method Action.DisposeJS()
            JS.Set("_actionCallback", origAction);
            // read back in our Action as an Action 
            // internally a Javascript Function reference is created and associated with this Action.
            // the auto created Function must be disposed by calling the extension method Action.DisposeJS()
            var readAction = JS.Get<Action<int>>("_actionCallback");
            readAction(testValue);
            // console output: Callback called: 42
            // dispose the Function created and associated with the read Action
            readAction.DisposeJS();
            // dispose the Callback created and associated with the original Action
            origAction.DisposeJS();
        }

        [TestMethod]
        public void FuncConverterTest()
        {
            int testValue = 42;
            var origFunc = new Func<int, int>((val) =>
            {
                return val;
            });
            // set a global Javascript var to our Func<int>
            // if this is the first time this Func is passed to Javascript a Callback will be created and associated to this Func for use in future serialization
            // the auto created Callback must be disposed by calling the extension method Func.DisposeJS()
            JS.Set("_funcCallback", origFunc);
            // read back in our Func as a Func 
            // internally a Javascript Function reference is created and associated with this Func.
            // the auto created Function must be disposed by calling the extension method Func.DisposeJS()
            var readFunc = JS.Get<Func<int, int>>("_funcCallback");
            var readVal = readFunc(testValue);
            if (readVal != testValue) throw new Exception("Unexpected result");
            // dispose the Function created and associated with the read Func
            readFunc.DisposeJS();
            // dispose the Callback created and associated with the original Func
            origFunc.DisposeJS();
        }

        [TestMethod]
        public void UnionTypeTest()
        {
            void UnionTypeTestMethod(string varName, Union<bool?, string?> unionTypeValue)
            {
                JS.Set(varName, unionTypeValue);
            }

            string stringValue = "Hello world!";
            UnionTypeTestMethod("_stringUnionValue", stringValue);
            if (stringValue != JS.Get<string?>("_stringUnionValue")) throw new Exception("Unexpected result");

            bool boolValue = true;
            UnionTypeTestMethod("_boolUnionValue", boolValue);
            if (boolValue != JS.Get<bool?>("_boolUnionValue")) throw new Exception("Unexpected result");
        }

        /// <summary>
        /// Uses File to test an IEnumerable Union type<br />
        /// Creates a new File instance using a string and a blob
        /// </summary>
        /// <exception cref="Exception"></exception>
        [TestMethod]
        public async Task UnionTypeArrayTest()
        {
            var fullString = "Hello World!";
            var strPart1 = fullString.Substring(0, fullString.IndexOf(" "));
            var strPart2 = fullString.Substring(fullString.IndexOf(" "));
            using var blob = new Blob(new string[] { strPart2 });
            using var file = new File([strPart1, blob], "filename.txt");
            var txt = await file.Text();
            if (txt != fullString) throw new Exception("Unexpected result");
        }


        [TestMethod]
        public void UnionNullTypeTest()
        {
            void UnionTypeTestMethod(string varName, Union<bool?, string?> unionTypeValue)
            {
                JS.Set(varName, unionTypeValue);
            }

            bool? nullableBoolValue = null;
            UnionTypeTestMethod("_boolUnionValue", nullableBoolValue);
            if (nullableBoolValue != JS.Get<bool?>("_boolUnionValue")) throw new Exception("Unexpected result");
        }

        /// <summary>
        /// Demonstrates using Undefinable with a Union type
        /// </summary>
        /// <exception cref="Exception"></exception>
        [TestMethod]
        public void UnionTypeWithUndefinedOptionTest()
        {
            void UnionTypeTestMethod(string varName, Union<bool?, string?, Undefinable?> unionTypeValue)
            {
                JS.Set(varName, unionTypeValue);
            }

            UnionTypeTestMethod("_unionValue", Undefinable.Undefined);
            if (!JS.IsUndefined("_unionValue")) throw new Exception("Unexpected result");

            bool? nullableBoolValue = null;
            UnionTypeTestMethod("_boolUnionValue", nullableBoolValue);
            if (nullableBoolValue != JS.Get<bool?>("_boolUnionValue")) throw new Exception("Unexpected result");

        }

        [TestMethod]
        public void GetUndefinedVarReturnsDefaultInt()
        {
            var w = JS.Get<int>("_somethingThatDoesNotExist");
            if (w != default) throw new Exception("Unexpected result");
        }

        [TestMethod]
        public void GetUndefinedVarReturnsDefaultNullable()
        {
            var w = JS.Get<int?>("_somethingThatDoesNotExist");
            if (w != default) throw new Exception("Unexpected result");
        }

        // JSObject
        [TestMethod]
        public void JSObjectPropertySetGet()
        {
            var w = JS.Get<Window>("window");
            var randName = Guid.NewGuid().ToString();
            w.Name = randName;
            if (w.Name != randName) throw new Exception("Interface property set/get failed");
        }

        [TestMethod]
        public void JSObjectArraySetGet()
        {
            var w = JS.Get<Window>("window");
            var randName = Guid.NewGuid().ToString();
            w.Name = randName;
            var array = new Window[] { w, w, w };
            JS.Set("_array", array);
            var arrayReadBack = JS.Get<Window[]>("_array");
            if (arrayReadBack.ToList().Where(w => w.Name != randName).Any()) throw new Exception("Interface array set/get failed");
        }

        [TestMethod]
        public async Task PromiseFromErroredTask()
        {
            using var promise = new Promise(Task.FromException(new Exception("Faulted promise")));
            try
            {
                await promise.ThenAsync();
                throw new Exception("Promise should have caused an exception");
            }
            catch
            { }
        }

        [TestMethod]
        public async Task PromiseFromCompletedTask()
        {
            var randValue = Guid.NewGuid().ToString();
            using var promise = new Promise<string>(Task.FromResult(randValue));
            var returnedValue = await promise.ThenAsync();
            if (returnedValue != randValue) throw new Exception("Promise return value mismatch");
        }

        [TestMethod]
        public async Task JSObjectPromiseFromTask()
        {
            var randValue = Guid.NewGuid().ToString();
            var tcs = new TaskCompletionSource<string>();
            using var promise = new Promise<string>(tcs.Task);
            Async.Run(async () =>
            {
                await Task.Delay(1);
                tcs.TrySetResult(randValue);
            });
            var returnedValue = await promise.ThenAsync();
            if (returnedValue != randValue) throw new Exception("Promise return value mismatch");
        }

        [TestMethod]
        public async Task JSObjectPromiseFromLambda()
        {
            var randValue = Guid.NewGuid().ToString();
            var tcs = new TaskCompletionSource<string>();
            using var promise = new Promise<string>(async () =>
            {
                await Task.Delay(1);
                return randValue;
            });
            var returnedValue = await promise.ThenAsync();
            if (returnedValue != randValue) throw new Exception("Promise return value mismatch");
        }

        [TestMethod]
        public async Task JSObjectPromiseRejectVoid()
        {
            var randValue = Guid.NewGuid().ToString();
            using var promise = new Promise(async () =>
            {
                await Task.Delay(1);
                throw new Exception();
            });
            try
            {
                await promise.ThenAsync();
                throw new Exception("Promise should have caused an exception");
            }
            catch
            { }
        }

        [TestMethod]
        public async Task JSObjectPromiseFromTaskVoid()
        {
            var randValue = Guid.NewGuid().ToString();
            var tcs = new TaskCompletionSource();
            using var promise = new Promise(tcs.Task);
            Async.Run(async () =>
            {
                await Task.Delay(1);
                tcs.TrySetResult();
            });
            await promise.ThenAsync();
        }

        [TestMethod]
        public async Task JSObjectPromiseFromLambdaVoid()
        {
            var randValue = Guid.NewGuid().ToString();
            var tcs = new TaskCompletionSource();
            using var promise = new Promise(async () =>
            {
                await Task.Delay(1);
            });
            await promise.ThenAsync();
        }

        [TestMethod]
        public void JSObjectUndefinedTest()
        {
            // Get an instance of the Window JSObject class that is revived in Javascript as undefined
            var undefinedWindow = JSObject<Window>.Undefined;
            JS.Set("_undefinedWindow", undefinedWindow);
            var isUndefined = JS.IsUndefined("_undefinedWindow");
            // isUndefined == true here
            if (!isUndefined) throw new Exception("Unexpected result");
        }

        [TestMethod]
        public void UndefinableTestInt()
        {
            // an example method that parameters that may take undefined as values
            void MethodWithUndefinableParams(string varName, Undefinable<int?>? window)
            {
                JS.Set(varName, window);
            }

            int? w = 5;
            // test to show the value is passed normally
            MethodWithUndefinableParams("_willBeDefined1", w);
            int? r = JS.Get<int?>("_willBeDefined1");
            if (r != w) throw new Exception("Unexpected result");

            w = null;
            // null defaults to passing as undefined
            MethodWithUndefinableParams("_willBeUndefined1", w);
            if (!JS.IsUndefined("_willBeUndefined1")) throw new Exception("Unexpected result");

            // if you need to pass null to an Undefinable parameter use Undefinable<T?>.Null
            MethodWithUndefinableParams("_willBeNull1", Undefinable<int?>.Null);
            if (JS.IsUndefined("_willBeNull1")) throw new Exception("Unexpected result");

            // another way to pass undefined
            MethodWithUndefinableParams("_willAlsoBeUndefined1", Undefinable<int?>.Undefined);
            if (!JS.IsUndefined("_willAlsoBeUndefined1")) throw new Exception("Unexpected result");
        }

        [TestMethod]
        public void UndefinableTestBool()
        {
            // an example method with a parameter that can also be null or undefined
            // T of Undefinable<T> must be nullable
            void MethodWithUndefinableParams(string varName, Undefinable<bool?>? window)
            {
                JS.Set(varName, window);
            }

            bool? w = false;
            // test to show the value is passed normally
            MethodWithUndefinableParams("_willBeDefined2", w);
            bool? r = JS.Get<bool?>("_willBeDefined2");
            if (r != w) throw new Exception("Unexpected result");

            w = null;
            // null defaults to passing as undefined
            MethodWithUndefinableParams("_willBeUndefined2", w);
            if (!JS.IsUndefined("_willBeUndefined2")) throw new Exception("Unexpected result");

            // if you need to pass null to an Undefinable parameter use Undefinable<T?>.Null
            MethodWithUndefinableParams("_willBeNull2", Undefinable<bool?>.Null);
            if (JS.IsUndefined("_willBeNull2")) throw new Exception("Unexpected result");

            // another way to pass undefined
            MethodWithUndefinableParams("_willAlsoBeUndefined2", Undefinable<bool?>.Undefined);
            if (!JS.IsUndefined("_willAlsoBeUndefined2")) throw new Exception("Unexpected result");
        }
    }
}
