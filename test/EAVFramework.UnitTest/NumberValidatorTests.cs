using EAVFramework.Validation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace EAVFramework.UnitTest
{
    [TestClass]
    public class NumberValidatorTests
    {
        [DataTestMethod]
        [DataRow("minimum", 4, 5, "Must be 5 or more")]
        [DataRow("maximum", 6, 5, "Must be 5 or less")]
        [DataRow("exclusiveMinimum", 5, 5, "Must be more than 5")]
        [DataRow("exclusiveMaximum", 5, 5, "Must be less than 5")]
        public void TheMessageSaysWhatTheValueMustBe(string rule, int value, int limit, string message)
        {
            var passed = new NumberValidator().ValidationPassed(value, new JObject { [rule] = limit }, out var error);

            Assert.IsFalse(passed);
            Assert.AreEqual(message, error.Error);
            Assert.AreEqual($"err-{rule}", error.Code);
            Assert.AreEqual("5", error.ErrorArgs[0].ToString());
        }

        [DataTestMethod]
        [DataRow("minimum", 5)]
        [DataRow("maximum", 5)]
        [DataRow("exclusiveMinimum", 6)]
        [DataRow("exclusiveMaximum", 4)]
        public void AValueWithinTheLimitPasses(string rule, int value) =>
            Assert.IsTrue(new NumberValidator().ValidationPassed(value, new JObject { [rule] = 5 }, out _));
    }
}
