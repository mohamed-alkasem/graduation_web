using Graduation_Project.Services;

namespace Graduation_Project.Tests
{
    /// <summary>
    /// Descriptions are capped before they are sent to the model. Without a cap the
    /// prompt grows without bound while only the completion is limited, so one pasted
    /// essay sets the cost of an evaluation.
    /// </summary>
    public class PromptTruncationTests
    {
        [Fact]
        public void Limit_is_four_thousand_characters()
        {
            Assert.Equal(4000, PromptText.MaxDescriptionChars);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(3999)]
        [InlineData(4000)]
        public void Text_at_or_under_the_limit_is_returned_whole(int length)
        {
            var text = new string('a', length);

            Assert.Equal(text, PromptText.TruncateDescription(text));
        }

        [Theory]
        [InlineData(4001)]
        [InlineData(40000)]
        public void Text_over_the_limit_is_cut_to_the_limit(int length)
        {
            var result = PromptText.TruncateDescription(new string('a', length));

            Assert.Equal(PromptText.MaxDescriptionChars, result.Length);
        }

        [Fact]
        public void Null_and_empty_become_empty()
        {
            Assert.Equal(string.Empty, PromptText.TruncateDescription(null));
            Assert.Equal(string.Empty, PromptText.TruncateDescription(string.Empty));
        }

        /// <summary>
        /// The matching path renders its own prompt text, so the cap can be observed
        /// end-to-end there: a long description must not reach the rendered payload.
        /// </summary>
        [Fact]
        public void Candidate_payload_truncates_each_project_description()
        {
            var student = TestData.BuildStudent();

            student.Projects.First().Description =
                new string('x', PromptText.MaxDescriptionChars * 3) + " PASTTHECUT";

            var promptText = CandidatePayloadBuilder.Build(student).ToPromptText();

            Assert.DoesNotContain("PASTTHECUT", promptText);

            // The long project contributes at most the limit, not three times it.
            Assert.True(
                promptText.Length < PromptText.MaxDescriptionChars * 2,
                $"rendered payload was {promptText.Length} characters");
        }

        /// <summary>
        /// Scrubbing runs before truncation. The other order could cut an identifier in
        /// half and leave a fragment the scrubber no longer recognises.
        /// </summary>
        [Fact]
        public void Scrubbing_happens_before_truncation()
        {
            var student = TestData.BuildStudent();

            // Identity sits at the very start, well inside the kept region.
            student.Projects.First().Description =
                $"Gelistiren: {TestData.FullName}, {TestData.Email}. " +
                new string('x', PromptText.MaxDescriptionChars * 2);

            var promptText = CandidatePayloadBuilder.Build(student).ToPromptText();

            Assert.DoesNotContain(TestData.FullName, promptText);
            Assert.DoesNotContain(TestData.Email, promptText);
            Assert.Contains("[REDACTED]", promptText);
        }
    }
}
