#nullable enable
using System;
#if GODOT
using System.Reflection;
using System.Runtime.CompilerServices;
#endif

namespace Core.Services.Implementations
{
    /// <summary>
    /// Detects whether the native Godot engine interop runtime is active or if execution
    /// is running headlessly inside a standalone CLI .NET test runner (<c>dotnet test</c>).
    /// </summary>
    public static class GodotEngineHelper
    {
        #region Properties

        /// <summary>
        /// Cached detection result indicating whether Godot native bindings are initialized.
        /// </summary>
        private static bool? _isInitialized;

        #endregion Properties

        #region Methods

        #region IsEngineInitialized
        /// <summary>
        /// Determines whether the native Godot engine function pointers are initialized.
        /// </summary>
        /// <returns><c>true</c> if running inside the Godot engine runtime; otherwise, <c>false</c>.</returns>
        public static bool IsEngineInitialized()
        {
            bool result = false;

            if (GodotEngineHelper._isInitialized.HasValue)
            {
                result = GodotEngineHelper._isInitialized.Value;
            }
            else
            {
#if GODOT
                bool hasNativeBinding = false;

                try
                {
                    FieldInfo[] fields = typeof(Godot.NativeInterop.NativeFuncs).GetFields(
                        BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);

                    int fieldIndex = 0;
                    while (fieldIndex < fields.Length && !hasNativeBinding)
                    {
                        FieldInfo currentField = fields[fieldIndex];
                        if (currentField.FieldType.IsValueType && !currentField.FieldType.IsPrimitive && !currentField.FieldType.IsEnum)
                        {
                            object? boxed = currentField.GetValue(null);
                            if (boxed != null)
                            {
                                IntPtr firstFnPtr = Unsafe.As<StrongBox<IntPtr>>(boxed).Value;
                                if (firstFnPtr != IntPtr.Zero)
                                {
                                    hasNativeBinding = true;
                                }
                                else
                                {
                                    //Do nothing
                                }
                            }
                            else
                            {
                                //Do nothing
                            }
                        }
                        else
                        {
                            //Do nothing
                        }

                        fieldIndex++;
                    }
                }
                catch
                {
                    //Do nothing
                }

                if (!hasNativeBinding)
                {
                    try
                    {
                        string processPath = Environment.ProcessPath ?? string.Empty;
                        if (processPath.Contains("godot", StringComparison.OrdinalIgnoreCase) &&
                            !processPath.Contains("testhost", StringComparison.OrdinalIgnoreCase))
                        {
                            hasNativeBinding = true;
                        }
                        else
                        {
                            //Do nothing
                        }
                    }
                    catch
                    {
                        //Do nothing
                    }
                }
                else
                {
                    //Do nothing
                }

                GodotEngineHelper._isInitialized = hasNativeBinding;
                result = hasNativeBinding;
#else
                GodotEngineHelper._isInitialized = false;
                result = false;
#endif
            }

            return result;
        }
        #endregion IsEngineInitialized

        #endregion Methods
    }
}
