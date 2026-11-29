using Emby.Naming.Common;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Configuration;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using StrmAssistant.Common;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace StrmAssistant.Tests
{
    public class SubtitleApiContractTests
    {
        [Fact]
        public void ExternalSubtitleChange_ComparesMTimeWhenPathSetUnchanged()
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", ".."));
            var source = File.ReadAllText(Path.Combine(root, "StrmAssistant/Common/SubtitleApi.cs"));

            Assert.Contains("ExternalSubtitleChangeTracker.HasMtimeChanged(item, writeTimes)", source);
            Assert.Contains("ExternalSubtitleChangeTracker.Remember(item, writeTimes)", source);
        }

        [Fact]
        public void ExternalSubtitleMtime_UsesObservedBaselineAcrossMetadataSaves()
        {
            var item = new Video { InternalId = 91001, DateLastSaved = DateTimeOffset.UtcNow.AddMinutes(-2) };
            var path = @"C:\temp\movie.chs.srt";
            var originalWriteTime = DateTime.UtcNow.AddMinutes(-1);
            var original = new Dictionary<string, DateTime> { [path] = originalWriteTime };

            Assert.True(ExternalSubtitleChangeTracker.HasMtimeChanged(item, original));

            item.DateLastSaved = DateTimeOffset.UtcNow;
            Assert.False(ExternalSubtitleChangeTracker.HasMtimeChanged(item, original));

            var reloaded = new Video { InternalId = item.InternalId, DateLastSaved = item.DateLastSaved };
            Assert.False(ExternalSubtitleChangeTracker.HasMtimeChanged(reloaded, original));

            var changed = new Dictionary<string, DateTime> { [path] = originalWriteTime.AddSeconds(1) };
            Assert.True(ExternalSubtitleChangeTracker.HasMtimeChanged(reloaded, changed));
        }

        [Fact]
        public void ExternalSubtitleMtime_ProcessedSnapshotDoesNotReportRepeatedChanges()
        {
            var item = new Video { InternalId = 91002 };
            var path = @"C:\temp\movie.eng.srt";
            var writeTime = DateTime.UtcNow;
            var snapshot = new Dictionary<string, DateTime> { [path] = writeTime };

            ExternalSubtitleChangeTracker.Remember(item, snapshot);

            Assert.False(ExternalSubtitleChangeTracker.HasMtimeChanged(item, snapshot));

            var missingFile = new Dictionary<string, DateTime>();
            Assert.True(ExternalSubtitleChangeTracker.HasMtimeChanged(item, missingFile));
        }

        [Fact]
        public void FindExternalSubtitleStreamsMethod_MatchesExactSignature()
        {
            var method = SubtitleApi.FindExternalSubtitleStreamsMethod(typeof(FakeResolver));

            Assert.NotNull(method);
            Assert.Equal(nameof(FakeResolver.Resolve), method.Name);
        }

        [Fact]
        public void FindExternalSubtitleStreamsMethod_RejectsWrongReturnType()
        {
            var method = SubtitleApi.FindExternalSubtitleStreamsMethod(typeof(WrongResolver));

            Assert.Null(method);
        }

        [Fact]
        public void FindSubtitleProbeUpdaterType_FindsUniqueExactContract()
        {
            var type = SubtitleApi.FindSubtitleProbeUpdaterType(new[]
            {
                typeof(WrongReturnProbe), typeof(WrongParametersProbe), typeof(ExactProbe)
            });

            Assert.Equal(typeof(ExactProbe), type);
        }

        [Fact]
        public void FindSubtitleProbeUpdaterType_RejectsAmbiguousContracts()
        {
            var type = SubtitleApi.FindSubtitleProbeUpdaterType(new[] { typeof(ExactProbe), typeof(AnotherExactProbe) });

            Assert.Null(type);
        }

        private class FakeResolver
        {
            internal List<MediaStream> Resolve(BaseItem item, int startIndex, IDirectoryService directoryService,
                LibraryOptions libraryOptions, NamingOptions namingOptions, bool clearCache) => null;
        }

        private class WrongResolver
        {
            internal string Resolve(BaseItem item, int startIndex, IDirectoryService directoryService,
                LibraryOptions libraryOptions, NamingOptions namingOptions, bool clearCache) => null;
        }

        private class ExactProbe
        {
            public ExactProbe(IMediaProbeManager mediaProbeManager) { }

            public Task<bool> Probe(BaseItem item, MediaStream stream, MetadataRefreshOptions options,
                LibraryOptions libraryOptions, CancellationToken cancellationToken) => Task.FromResult(true);
        }

        private class AnotherExactProbe
        {
            public AnotherExactProbe(IMediaProbeManager mediaProbeManager) { }

            public Task<bool> Probe(BaseItem item, MediaStream stream, MetadataRefreshOptions options,
                LibraryOptions libraryOptions, CancellationToken cancellationToken) => Task.FromResult(true);
        }

        private class WrongReturnProbe
        {
            public WrongReturnProbe(IMediaProbeManager mediaProbeManager) { }

            public Task<string> Probe(BaseItem item, MediaStream stream, MetadataRefreshOptions options,
                LibraryOptions libraryOptions, CancellationToken cancellationToken) => Task.FromResult("wrong");
        }

        private class WrongParametersProbe
        {
            public WrongParametersProbe(IMediaProbeManager mediaProbeManager) { }

            public Task<bool> Probe(BaseItem item, MediaStream stream, MetadataRefreshOptions options,
                LibraryOptions libraryOptions) => Task.FromResult(true);
        }
    }
}
