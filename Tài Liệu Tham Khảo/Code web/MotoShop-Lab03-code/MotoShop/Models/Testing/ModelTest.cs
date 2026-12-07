using System;

namespace MotoShop.Models.Testing
{
    // The result of one test case, shown as one row on the test page
    public class TestResult
    {
        public TestResult(string name, bool passed, string detail)
        {
            Name = name;
            Passed = passed;
            Detail = detail;
        }

        public string Name { get; }
        public bool Passed { get; }
        public string Detail { get; }
    }

    // A minimal test helper used to check the Model from a controller
    public static class ModelTest
    {
        // Runs one test case: no exception = Passed, any exception = Failed
        public static TestResult Run(string name, Action test)
        {
            try
            {
                test();
                return new TestResult(name, true, "OK");
            }
            catch (Exception ex)
            {
                return new TestResult(name, false, ex.Message);
            }
        }

        // Fails the test case when the condition is false
        public static void Expect(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception("Expectation failed: " + message);
            }
        }

        // Passes only if the action throws TException (the rule rejected the input)
        public static void ExpectThrows<TException>(Action action)
            where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException)
            {
                return;   // the expected exception was thrown
            }
            throw new Exception("Expected " + typeof(TException).Name +
                                ", but no exception was thrown.");
        }
    }
}
