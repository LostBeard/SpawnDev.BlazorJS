(function () {
    // Blazor Wasm's JS interop reviver can throw an exception when reviving a JS 
    // object like a cross-origin window simply by looking for a property that 
    // does not exist like '__internalId'.
    // This patch simply allows the revive to work without crashing
    const originalHasOwnPropertyPrototype = Object.prototype.hasOwnProperty;
    Object.prototype.hasOwnProperty = function (prop) {
        try {
            // Attempt the normal engine execution
            return originalHasOwnPropertyPrototype.apply(this, [prop]);
        } catch (error) {
            // Catch DOMException / SecurityError (e.g., cross-origin window access)
            if (error instanceof DOMException || error.name === 'SecurityError') {
                // Return false so Blazor treats it as a non-existent property
                return false;
            }
            // Re-throw genuine, unrelated engine errors
            throw error;
        }
    };
    // helper function used in place of 'in' operator for checking if a property exists to allow a consistent operation regardless of obj's type
    function _in(key, obj) {
        if (obj === null || obj === void 0) return false;
        try {
            return key in Object(obj);
        } catch { }
        return false;
    }
    class BlazorJSInterop {
        constructor() {
            this.runtimeReady = false;
            this.reviverAttached = false;
            this.callbacks = {};
            this.asyncCallbacks = {};
            this.verbose = false; // set to true to enable verbose logging
        }
        // *************************************************
        // ************ Object Property Methods ************
        // *************************************************
        // returns bool
        ObjectPropertyEquals(obj, key, obj2, full) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { target, shortCircuit } = this.pathObjectInfo(obj, key);
            return full ? target === obj2 : target == obj2;
        }
        // returns string
        ObjectPropertyTypeOf(obj, key) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { target, shortCircuit } = this.pathObjectInfo(obj, key);
            return typeof target;
        }
        // returns string or undefined
        ObjectPropertyConstructorName(obj, key) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { target, shortCircuit } = this.pathObjectInfo(obj, key);
            return target?.constructor?.name;
        }
        // returns string[]
        ObjectPropertyConstructorNames(obj, key) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { target, shortCircuit } = this.pathObjectInfo(obj, key);
            return this.ObjectConstructorNames(target);
        }
        // returns any
        ObjectPropertyCall(obj, key, args) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { target, parent, shortCircuit } = this.pathObjectInfo(obj, key);
            if (shortCircuit) return;
            // Reflect.apply: a callable object whose prototype was replaced (Transformers.js pipelines) has no apply
            return Reflect.apply(target, parent, args ?? []);
        }
        // returns any
        ObjectPropertyNew(obj, key, args) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { target, shortCircuit } = this.pathObjectInfo(obj, key);
            if (shortCircuit) return;
            return args ? new target(...args) : new target();
        }
        // returns string[]
        ObjectPropertyKeys(obj, key, hasOwnProperty) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { target, shortCircuit } = this.pathObjectInfo(obj, key);
            var keys = [];
            if (hasOwnProperty && target.hasOwnProperty) {
                for (var k in target) {
                    if (typeof k !== 'string') continue;
                    if (target.hasOwnProperty(k)) {
                        keys.push(k);
                    }
                }
                var ownKeys = Reflect.ownKeys(target).filter(o => typeof o === 'string');
                for (var k of ownKeys) {
                    if (keys.indexOf(k) == -1 && target.hasOwnProperty(k)) {
                        keys.push(k);
                    }
                }
            } else {
                for (var k in target) {
                    if (typeof k !== 'string') continue;
                    keys.push(k);
                }
                var ownKeys = Reflect.ownKeys(target).filter(o => typeof o === 'string');
                for (var k of ownKeys) {
                    if (keys.indexOf(k) == -1) {
                        keys.push(k);
                    }
                }
            }
            return keys;
        }
        // returns bool
        ObjectPropertyInstanceOf(obj, key, type) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { target, shortCircuit } = this.pathObjectInfo(obj, key);
            return target instanceof type;
        }
        // returns any - the value of the property
        ObjectPropertyGet(obj, key) {
            var ret = null;
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { target, parent, shortCircuit } = this.pathObjectInfo(obj, key);
            if (typeof target === "function" && typeof target.bind === "function") {
                ret = target.bind(parent);
            } else {
                ret = target;
            }
            return ret;
        }
        // returns undefined
        ObjectPropertySet(obj, key, value) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { parent, propertyName, shortCircuit } = this.pathObjectInfo(obj, key);
            if (shortCircuit) return;
            parent[propertyName] = value;
        }
        // returns bool
        ObjectPropertyDelete(obj, key) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { parent, propertyName, shortCircuit } = this.pathObjectInfo(obj, key);
            if (shortCircuit) return true;
            return delete parent[propertyName];
        }
        // returns bool
        ObjectPropertyIn(obj, key) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var { parent, propertyName, shortCircuit } = this.pathObjectInfo(obj, key);
            if (shortCircuit) return false;
            return _in(propertyName, parent);
        }
        // *****************************************************
        // ************ globalThis Property Methods ************
        // *****************************************************
        // returns bool
        GlobalPropertyEquals(key, obj2, full) {
            return this.ObjectPropertyEquals(globalThis, key, obj2, full);
        }
        // returns string
        GlobalPropertyTypeOf(key) {
            return this.ObjectPropertyTypeOf(globalThis, key);
        }
        // returns string or null
        GlobalPropertyConstructorName(key) {
            return this.ObjectPropertyConstructorName(globalThis, key);
        }
        // returns string or null
        GlobalPropertyConstructorNames(key) {
            return this.ObjectPropertyConstructorNames(globalThis, key);
        }
        // returns string or null
        GlobalConstructorName() {
            return this.ObjectConstructorName(globalThis);
        }
        // returns string[]
        GlobalConstructorNames() {
            return this.ObjectConstructorNames(globalThis);
        }
        // returns any
        GlobalPropertyCall(key, args) {
            switch (key) {
                case 'import': return import(args[0]);
            }
            return this.ObjectPropertyCall(globalThis, key, args);
        }
        // returns any
        GlobalPropertyNew(key, args) {
            return this.ObjectPropertyNew(globalThis, key, args);
        }
        // returns string[]
        GlobalPropertyKeys(key, hasOwnProperty) {
            return this.ObjectPropertyKeys(globalThis, key, hasOwnProperty);
        }
        // returns string[]
        GlobalKeys(hasOwnProperty) {
            return this.ObjectKeys(globalThis, hasOwnProperty);
        }
        // returns bool
        GlobalPropertyInstanceOf(key, type) {
            return this.ObjectPropertyInstanceOf(globalThis, key, type);
        }
        // returns the value of the property
        GlobalPropertyGet(key) {
            return this.ObjectPropertyGet(globalThis, key);
        }
        // returns undefined
        GlobalPropertySet(key, value) {
            return this.ObjectPropertySet(globalThis, key, value);
        }
        // returns bool
        GlobalPropertyDelete(key) {
            return this.ObjectPropertyDelete(globalThis, key);
        }
        // returns bool
        GlobalPropertyIn(key) {
            return this.ObjectPropertyIn(globalThis, key);
        }
        // ****************************************
        // ************ Object Methods ************
        // ****************************************
        // returns bool
        ObjectEquals(obj, obj2, full) {
            return full ? obj === obj2 : obj == obj2;
        }
        // returns string
        ObjectTypeOf(obj) {
            return typeof obj;
        }
        // returns string or null
        ObjectConstructorName(obj) {
            return obj?.constructor?.name;
        }
        // returns string[]
        ObjectConstructorNames(obj) {
            var constructorNames = [];
            if (obj === void 0 || obj === null) return constructorNames;
            var o = obj;
            var cName;
            while (1) {
                o = Object.getPrototypeOf(o);
                cName = o?.constructor?.name;
                if (!cName) break;
                if (constructorNames.indexOf(cName) !== -1) continue;
                constructorNames.push(cName);
            }
            return constructorNames;
        }
        // returns any
        ObjectCall(obj, args) {
            return Reflect.apply(obj, null, args ?? []);
        }
        // returns any
        ObjectNew(obj, args) {
            return args ? new obj(...args) : new obj();
        }
        // returns string[]
        ObjectKeys(obj, hasOwnProperty) {
            if (obj === void 0 || obj === null) throw new Error('obj null or undefined');
            var keys = [];
            if (hasOwnProperty && obj.hasOwnProperty) {
                for (var k in obj) {
                    if (obj.hasOwnProperty(k)) {
                        if (typeof k !== 'string') continue;
                        keys.push(k);
                    }
                }
                var ownKeys = Reflect.ownKeys(obj).filter(o => typeof o === 'string');
                for (var k of ownKeys) {
                    if (keys.indexOf(k) == -1 && obj.hasOwnProperty(k)) {
                        keys.push(k);
                    }
                }
            } else {
                for (var k in obj) {
                    if (typeof k !== 'string') continue;
                    keys.push(k);
                }
                var ownKeys = Reflect.ownKeys(obj).filter(o => typeof o === 'string');
                for (var k of ownKeys) {
                    if (keys.indexOf(k) == -1) {
                        keys.push(k);
                    }
                }
            }
            return keys;
        }
        // returns bool
        ObjectInstanceOf(obj, type) {
            return obj instanceof type;
        }
        // returns any
        ObjectGet(obj) {
            return obj;
        }
        // returns null or long[]
        ObjectToDotNetRefArray(obj) {
            if (obj === null || obj === void 0) return null;
            var ret = [];
            for (var o of obj) ret.push(o === null || o === void 0 ? -1 : this.createJSObjectReference(o).__jsObjectId);
            return ret;
        }
        // ******************************************
        // ************ Callback Methods ************
        // ******************************************
        DisposeCallback(callbackId) {
            if (this.callbacks[callbackId]) delete this.callbacks[callbackId];
        }
        DisposeCallbackAsync(callbackAsyncId) {
            if (this.asyncCallbacks[callbackAsyncId]) delete this.asyncCallbacks[callbackAsyncId];
        }
        // ****************************************
        // ************ Invoke Method *************
        // ****************************************
        // the below methods are the only Javascript methods that the C# BlazorJSRuntime will call.
        // Invoke and InvokeAsync call other Javascript BlazorJSInterop methods and prepare the return value for C#
        Invoke(fnName, args, returnType) {
            this.runtimeReady = true;
            var ret = this[fnName](...args);
            if (returnType === void 0 || returnType === null) return;
            return this.serializeToDotNet(ret, returnType);
        }
        async InvokeAsync(fnName, args, returnType) {
            this.runtimeReady = true;
            var ret = await this[fnName](...args);
            if (returnType === void 0 || returnType === null) return;
            return this.serializeToDotNet(ret, returnType);
        }
        interopReadyCheck() {
            this.runtimeReady = true;
            return true;
        }
        // ****************************************
        // ************ Internal Methods **********
        // ****************************************
        createJSObjectReference(o) {
            var mustWrap = this.createJSObjectReferenceMustWrapType(o);
            if (mustWrap) o = this.wrapJSObject(o);
            return DotNet.createJSObjectReference(o);
        }
        wrapJSObject(o) {
            return { __wrappedJSObject: o };
        }
        heapViewTagger(value) {
            const runtimeModule = globalThis.Blazor?.runtime?.Module || globalThis.Module;
            const liveBuffer = runtimeModule.HEAPU8.buffer;
            if (this.arrayBufferIsView(value)) {
                // if it is attached to the current heap make sure it has heapViewInfo
                if (value.buffer === liveBuffer && !value._heapViewInfo) {
                    // this ArrayBuffer view is a view on the .Net heap and needs info saved
                    value._heapViewInfo = {
                        viewType: value.constructor.name,
                        address: value.byteOffset,
                        byteLength: value.byteLength,
                        heapSize: liveBuffer.byteLength
                    };
                    if (this.verbose) console.log('Tagged heap view', value);
                }
            } else if (value === liveBuffer && !value._heapAutoRestore) {
                value._heapAutoRestore = 1;
                if (this.verbose) console.log('Tagged heap', value);
            }
        }
        heapViewRestore(value) {
            var _this = this;
            const constructorName = value.constructor?.name;
            const runtimeModule = globalThis.Blazor?.runtime?.Module || globalThis.Module;
            const liveBuffer = runtimeModule.HEAPU8.buffer;
            // ArrayBuffer views on the .Net heap can become detached whe nit is resized.
            // This code was added to this reviver to allow detached heap views to always revive as attached
            // heap views by replacing detached views with new ones.
            //
            // if view (value) is detached,
            // - first check for an existing view replacement and if it is not itself detached use that
            // - if there is no existing replacement or it is detached we create a new replacement and use that
            var heapViewInfo = value._heapViewInfo;
            const valueIsValidView = heapViewInfo.byteLength === value.byteLength && (value.buffer?.byteLength ?? 0) > 0;
            if (valueIsValidView) {
                // return the view that is still valid
                return value;
            }
            // check if it already has a valid override view
            const overrideViewIsValid = heapViewInfo.byteLength === value._overrideView?.byteLength && (value._overrideView?.buffer?.byteLength ?? 0) > 0;
            if (overrideViewIsValid) {
                // return the already existing and still valid override view
                return value._overrideView;
            }
            // create the new view
            const TypedArrayConstructor = globalThis[heapViewInfo.viewType];
            const elementSize = TypedArrayConstructor.BYTES_PER_ELEMENT ?? 1;
            const length = heapViewInfo.byteLength / elementSize;
            // new TypedArray/DataView
            value._overrideView = new TypedArrayConstructor(liveBuffer, heapViewInfo.address, length);
            // attach the heapView info to it
            value._overrideView._heapViewInfo = Object.assign({}, heapViewInfo, { heapSize: liveBuffer.byteLength });
            if (_this.verbose) {
                if (value.buffer) {
                    console.log('Recreated heap view', value._overrideView._heapViewInfo);
                } else {
                    console.log('Created heap view', value._overrideView._heapViewInfo);
                }
            } 
            // return the new valid view
            return value._overrideView;
        }
        serializeToDotNet(value, returnType) {
            var typeOfValue = typeof value;
            if (typeOfValue === 'undefined') {
                typeOfValue = 'object';
                value = null;
            }
            // heap view info check
            // checks if this is an ArrayBuffer view on the .Net heap, and if it is it makes sure it is properly tagged for revive
            if (value && typeof value === 'object') {
                if (_in('_heapViewInfo', value)) {
                    value =  this.heapViewRestore(value);
                }
                this.heapViewTagger(value);
            }
            if (!returnType) {
                return value;
            }
            var isOverridden = returnType >= 128;
            var desiredType = isOverridden ? returnType - 128 : returnType;
            switch (desiredType) {
                case DotNet.JSCallResultType.Default:
                    break;
                case DotNet.JSCallResultType.JSObjectReference:
                    if (this.createJSObjectReferenceMustWrapType(typeOfValue)) {
                        value = this.wrapJSObject(value);
                    }
                    break;
                case DotNet.JSCallResultType.JSStreamReference:
                    break;
                case DotNet.JSCallResultType.JSVoidResult:
                    break;
                default:
                    break;
            }
            if (!isOverridden) {
                return value;
            }
            // overridden so serialize it here
            switch (desiredType) {
                case DotNet.JSCallResultType.Default:
                    return value;
                case DotNet.JSCallResultType.JSObjectReference:
                    return value === null ? null : DotNet.createJSObjectReference(value);
                case DotNet.JSCallResultType.JSStreamReference:
                    {
                        // TODO test and fix if needed
                        var n = DotNet.createJSStreamReference(value);
                        var r = JSON.stringify(n);
                        return BINDING.js_string_to_mono_string(r)
                    }
                case DotNet.JSCallResultType.JSVoidResult:
                    return null;
                default:
                    throw new Error(`Invalid JS call result type '${desiredType}'.`)
            }
        }
        createJSObjectReferenceMustWrapType(typeofValue) {
            switch (typeofValue) {
                case 'object':
                    return false;
                case 'symbol':
                case 'function':
                case 'string':
                    return true;
                default:
                    return true;
            }
        }
        pathObjectInfo(rootObject, path) {
            if (rootObject === null || rootObject === void 0) {
                // callers must call with the globalThis if they wish to use it as the rootObject.
                throw new DOMException('blazorJSInterop.pathObjectInfo error: rootObject cannot be null');
            }
            var parent = rootObject;
            var target;
            var propertyName;
            var shortCircuit = false;
            if (typeof path === 'string' && !(_in(path, parent))) {
                var parts = path.split('.');
                propertyName = parts[parts.length - 1];
                var part;
                for (var i = 0; i < parts.length - 1; i++) {
                    part = parts[i];
                    if (part[part.length - 1] === '?') {
                        // ? null conditonal found
                        // if parent does not exist allow undefined/null parent instead of throwing exception
                        part = part.substring(0, part.length - 1);
                        parent = parent[part];
                        if (parent === void 0 || parent === null) {
                            shortCircuit = true;
                            break;
                        }
                    }
                    else {
                        parent = parent[part];
                    }
                }
                if (!shortCircuit) {
                    target = parent[propertyName];
                }
            }
            else {
                propertyName = path;
                target = parent[propertyName];
            }
            return {
                shortCircuit,   // bool - true if the pathfinding short circuited due to a null-conditional
                parent,         // any - only null or undefined if short circuited due to a null-conditional
                propertyName,   // any
                target,         // any
            };
        }
        arrayBufferIsView(obj) {
            try {
                return ArrayBuffer.isView(obj);
            } catch {
                return false;
            }
        }
        customReviverfunction(key, value) {
            var _this = this;
            if (value && typeof value === 'object') {
                if (_in('_heapViewInfo', value)) {
                    return _this.heapViewRestore(value);
                } else if (_in('_heapAutoRestore', value)) {
                    const runtimeModule = globalThis.Blazor?.runtime?.Module || globalThis.Module;
                    return runtimeModule.HEAPU8.buffer;
                } else if (_in('_callbackId', value)) {
                    var _callbackId = value._callbackId;
                    var callback = _this.callbacks[_callbackId];
                    if (callback) return callback;
                    callback = function fn() {
                        if (callback !== _this.callbacks[_callbackId]) {
                            if (_this.verbose) console.warn('Disposed callback called.', _callbackId);
                            return;
                        }
                        var ret = null;
                        var args = ["Invoke"];
                        var paramTypes = value._paramTypes;
                        for (var i = 0; i < paramTypes.length; i++) {
                            var v = i < arguments.length ? arguments[i] : null;
                            var jsCallResultType = paramTypes[i];
                            v = _this.serializeToDotNet(v, jsCallResultType);
                            args.push(v);
                        }
                        try {
                            ret = value._callback.invokeMethod.apply(value._callback, args);
                            if (!value._returnVoid) return ret;
                        } catch (ex) {
                            console.error('Callback invokeMethod error:', args, ret, ex);
                        }
                    };
                    _this.callbacks[_callbackId] = callback;
                    return callback;
                }
                else if (_in('_callbackAsyncId', value)) {
                    var _callbackId = value._callbackAsyncId;
                    var callback = _this.asyncCallbacks[_callbackId];
                    if (callback) return callback;
                    callback = function fn() {
                        if (callback !== _this.asyncCallbacks[_callbackId]) {
                            if (_this.verbose) console.warn('Disposed async callback called.', _callbackId);
                            return;
                        }
                        var ret = null;
                        var args = ["InvokeAsync"];
                        var paramTypes = value._paramTypes;
                        for (var i = 0; i < paramTypes.length; i++) {
                            var v = i < arguments.length ? arguments[i] : null;
                            var jsCallResultType = paramTypes[i];
                            v = _this.serializeToDotNet(v, jsCallResultType);
                            args.push(v);
                        }
                        try {
                            // call async invoke
                            ret = value._callback.invokeMethodAsync.apply(value._callback, args);
                            if (!value._returnVoid) return ret;
                        } catch (ex) {
                            console.error('Callback invokeMethod error:', args, ret, ex);
                        }
                    };
                    _this.asyncCallbacks[_callbackId] = callback;
                    return callback;
                }
                else if (_in('__wrappedJSObject', value)) {
                    return value.__wrappedJSObject;
                }
                else if (_in('__undefinedref__', value)) {
                    return;
                }
                else if (_in('$bigint', value)) {
                    return BigInt(value.$bigint);
                }
            }
            return value;
        }
        attachReviver() {
            if (globalThis.DotNet && !this.reviverAttached) {
                globalThis.DotNet.attachReviver(blazorJSInterop.customReviverfunction.bind(this));
                this.reviverAttached = true;
            }
            return this.reviverAttached;
        }
        async runtimeReadyCheckAsync() {
            if (!this.runtimeReady && globalThis.DotNet) {
                try {
                    this.runtimeReady = await globalThis.DotNet.invokeMethodAsync("SpawnDev.BlazorJS", "RuntimeReadyCheck");
                } catch { }
            }
            return this.runtimeReady;
        }
        runtimeReadyCheck() {
            if (!this.runtimeReady && globalThis.DotNet) {
                try {
                    this.runtimeReady = globalThis.DotNet.invokeMethod("SpawnDev.BlazorJS", "RuntimeReadyCheck");
                } catch { }
            }
            return this.runtimeReady;
        }
    }
    var blazorJSInterop = new BlazorJSInterop();
    globalThis.blazorJSInterop = blazorJSInterop;
    blazorJSInterop.attachReviver();
    // Below code adds support for serializing BigInt
    // https://developer.mozilla.org/en-US/docs/Web/JavaScript/Reference/Global_Objects/BigInt#use_within_json
    BigInt.prototype.toJSON = function () {
        return { $bigint: this.toString() };
    };
})()
