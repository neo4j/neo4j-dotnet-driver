// Copyright (c) "Neo4j"
// Neo4j Sweden AB [https://neo4j.com]
// 
// Licensed under the Apache License, Version 2.0 (the "License").
// You may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// 
//     http://www.apache.org/licenses/LICENSE-2.0
// 
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.Connector;
using Neo4j.Driver.Internal.HomeDbCaching;
using Neo4j.Driver.Internal.Logging;
using Neo4j.Driver.Internal.Routing;
using Xunit;

namespace Neo4j.Driver.Tests.Routing;

public static class RoutingTableManagerTests
{
    private static readonly Uri server01 = new("bolt://server-01");
    private static readonly Uri server02 = new("bolt://server-02");
    private static readonly Uri server03 = new("bolt://server-03");
    private static readonly Uri server04 = new("bolt://server-04");
    private static readonly Uri server05 = new("bolt://server-05");
    private static readonly Uri server06 = new("bolt://server-06");
    private static readonly Uri server07 = new("bolt://server-07");
    private static readonly Uri server08 = new("bolt://server-08");
    private static readonly Uri server09 = new("bolt://server-09");

    internal static Uri InitialUri = new("neo4j://neo4j.com:6060");

    internal static RoutingTableManager NewRoutingTableManager(
        IRoutingTable routingTable,
        IClusterConnectionPoolManager poolManager,
        IDiscovery discovery = null,
        IInitialServerAddressProvider addressProvider = null,
        INeo4jLogger neo4JLogger = null)
    {
        if (addressProvider == null)
        {
            addressProvider = new InitialServerAddressProvider(
                InitialUri,
                new PassThroughServerAddressResolver(),
                new DriverContext(InitialUri, AuthTokenManagers.None, new Config()));
        }

        if (discovery == null)
        {
            discovery = Mock.Of<IDiscovery>();
        }

        return new RoutingTableManager(
            addressProvider,
            discovery,
            poolManager,
            neo4JLogger ?? NullNeo4JLogger.Instance,
            TimeSpan.Zero,
            routingTable);
    }

    internal static Mock<IRoutingTable> NewMockedRoutingTable(AccessMode mode, Uri uri, string database)
    {
        var mock = new Mock<IRoutingTable>();
        mock.Setup(m => m.IsStale(It.IsAny<AccessMode>())).Returns(false);
        var list = new List<Uri>();
        if (uri != null)
        {
            list.Add(uri);
        }

        switch (mode)
        {
            case AccessMode.Read:
                mock.Setup(m => m.Readers).Returns(list);
                break;

            case AccessMode.Write:
                mock.Setup(m => m.Writers).Returns(list);
                break;

            default:
                throw new InvalidOperationException($"unknown access mode {mode}");
        }

        mock.Setup(m => m.Database).Returns(database);

        mock.Setup(m => m.Remove(It.IsAny<Uri>())).Callback<Uri>(u => list.Remove(u));
        return mock;
    }

    internal static IRoutingTable NewRoutingTable(
        IEnumerable<Uri> routers = null,
        IEnumerable<Uri> readers = null,
        IEnumerable<Uri> writers = null,
        string database = "")
    {
        // assign default value of uri
        if (routers == null)
        {
            routers = new Uri[0];
        }

        if (readers == null)
        {
            readers = new Uri[0];
        }

        if (writers == null)
        {
            writers = new Uri[0];
        }

        return new RoutingTable(database, routers, readers, writers, 1000);
    }

    public class UpdateRoutingTableWithInitialUriFallbackMethod
    {
        [Fact]
        public void ShouldPrependInitialRouterIfWriterIsAbsent()
        {
            // Given
            var routers = new List<Uri>();
            var routingTableMock = new Mock<IRoutingTable>();
            routingTableMock.Setup(x => x.PrependRouters(It.IsAny<IEnumerable<Uri>>()))
                .Callback<IEnumerable<Uri>>(r => r.Single().Should().Be(InitialUri));

            routingTableMock.Setup(x => x.Routers).Returns(routers);
            routingTableMock.Setup(x => x.Database).Returns("");
            routingTableMock.Setup(x => x.IsReadingInAbsenceOfWriter(AccessMode.Read)).Returns(true);

            var poolManagerMock = new Mock<IClusterConnectionPoolManager>();
            poolManagerMock.Setup(x => x.AddConnectionPoolAsync(It.IsAny<IEnumerable<Uri>>()))
                .Returns(Task.CompletedTask)
                .Callback<IEnumerable<Uri>>(r => r.Single().Should().Be(InitialUri));

            var manager = NewRoutingTableManager(routingTableMock.Object, poolManagerMock.Object);

            // When
            // should throw an exception as the initial routers should not be tried again
            manager.Awaiting(
                    m =>
                        m.UpdateRoutingTableAsync(AccessMode.Read, "", null, Bookmarks.Empty))
                .Should()
                .Throw<ServiceUnavailableException>();

            // Then
            poolManagerMock.Verify(x => x.AddConnectionPoolAsync(It.IsAny<IEnumerable<Uri>>()), Times.Once);
            routingTableMock.Verify(x => x.PrependRouters(It.IsAny<IEnumerable<Uri>>()), Times.Once);
        }

        [Fact]
        public async Task ShouldAddInitialUriWhenNoAvailableRouters()
        {
            // Given
            var routers = new List<Uri>();
            var routingTableMock = new Mock<IRoutingTable>();
            routingTableMock.Setup(x => x.PrependRouters(It.IsAny<IEnumerable<Uri>>()))
                .Callback<IEnumerable<Uri>>(r => routers.AddRange(r));

            routingTableMock.Setup(x => x.Routers).Returns(routers);
            routingTableMock.Setup(x => x.Database).Returns("");

            var poolManagerMock = new Mock<IClusterConnectionPoolManager>();
            poolManagerMock.Setup(x => x.AddConnectionPoolAsync(It.IsAny<IEnumerable<Uri>>()))
                .Returns(Task.CompletedTask)
                .Callback<IEnumerable<Uri>>(r => r.Single().Should().Be(InitialUri));

            poolManagerMock.Setup(x => x.CreateClusterConnectionAsync(InitialUri, It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>());

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        It.IsAny<string>(),
                        It.IsAny<SessionConfig>(),
                        It.IsAny<Bookmarks>(),
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(Mock.Of<IRoutingTable>());

            var manager = NewRoutingTableManager(routingTableMock.Object, poolManagerMock.Object, discovery.Object);

            // When
            await manager.UpdateRoutingTableAsync(AccessMode.Read, "", null, Bookmarks.Empty);

            // Then
            poolManagerMock.Verify(x => x.AddConnectionPoolAsync(It.IsAny<IEnumerable<Uri>>()), Times.Once);
            routingTableMock.Verify(x => x.PrependRouters(It.IsAny<IEnumerable<Uri>>()), Times.Once);
        }

        [Fact]
        public async Task ShouldNotTryInitialUriIfAlreadyTried()
        {
            // Given
            var a = new Uri("neo4j://123:456");
            var b = new Uri("neo4j://123:789");
            var s = a; // should not be retried
            var t = new Uri("neo4j://222:123"); // this should be retried

            var routers = new List<Uri>(new[] { a, b });
            var routingTableMock = new Mock<IRoutingTable>();
            routingTableMock.Setup(x => x.PrependRouters(It.IsAny<IEnumerable<Uri>>()))
                .Callback<IEnumerable<Uri>>(r => routers.AddRange(r));

            routingTableMock.Setup(x => x.Routers).Returns(routers);
            routingTableMock.Setup(x => x.Database).Returns("");

            var poolManagerMock = new Mock<IClusterConnectionPoolManager>();
            poolManagerMock.Setup(x => x.AddConnectionPoolAsync(It.IsAny<IEnumerable<Uri>>()))
                .Returns(Task.CompletedTask)
                .Callback<IEnumerable<Uri>>(r => r.Single().Should().Be(t));

            poolManagerMock.Setup(x => x.CreateClusterConnectionAsync(t, It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>());

            var initialUriSet = new HashSet<Uri> { s, t };
            var mockProvider = new Mock<IInitialServerAddressProvider>();
            mockProvider.Setup(x => x.Get()).Returns(initialUriSet);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(Mock.Of<IRoutingTable>());

            var manager =
                NewRoutingTableManager(
                    routingTableMock.Object,
                    poolManagerMock.Object,
                    discovery.Object,
                    mockProvider.Object);

            // When
            await manager.UpdateRoutingTableAsync(AccessMode.Read, "", null, Bookmarks.Empty);

            // Then
            // verify the method is actually called
            poolManagerMock.Verify(x => x.AddConnectionPoolAsync(new[] { t }), Times.Once);
            routingTableMock.Verify(x => x.PrependRouters(new[] { t }), Times.Once);
        }
    }

    public class UpdateRoutingTableMethod
    {
        [Fact]
        public async Task ShouldForgetAndTryNextRouterWhenConnectionIsNull()
        {
            // Given
            var uriA = new Uri("neo4j://123:456");
            var uriB = new Uri("neo4j://123:789");

            // This ensures that uri and uri2 will return in order
            var routingTable = new RoutingTable(null, new List<Uri> { uriA, uriB });
            var poolManagerMock = new Mock<IClusterConnectionPoolManager>();
            poolManagerMock.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync((ClusterConnection)null);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .Throws<NotSupportedException>();

            var manager = NewRoutingTableManager(routingTable, poolManagerMock.Object, discovery.Object);

            // When
            var newRoutingTable =
                await manager.UpdateRoutingTableAsync(routingTable, AccessMode.Read, "", null, Bookmarks.Empty);

            // Then
            newRoutingTable.Should().BeNull();
            routingTable.All().Should().BeEmpty();
        }

        [Fact]
        public async Task ShouldForgetAndTryNextRouterWhenFailedWithConnectionError()
        {
            // Given
            var uriA = new Uri("neo4j://123:456");
            var uriB = new Uri("neo4j://123:789");
            var connA = new Mock<IConnection>().Object;
            var connB = new Mock<IConnection>().Object;

            // This ensures that uri and uri2 will return in order
            var routingTable = new RoutingTable(null, new List<Uri> { uriA, uriB });
            var poolManagerMock = new Mock<IClusterConnectionPoolManager>();
            poolManagerMock.SetupSequence(
                    x => x.CreateClusterConnectionAsync(
                        It.IsAny<Uri>(),
                        It.IsAny<SessionConfig>()))
                .ReturnsAsync(connA)
                .ReturnsAsync(connB);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        null,
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .Callback(
                    (IConnection c, string _, SessionConfig _, Bookmarks _, IHomeDbCache _) =>
                        throw new NotSupportedException($"Unknown uri: {c.Server.Address}"));

            discovery.Setup(
                    x => x.DiscoverAsync(connA, "", null, Bookmarks.Empty, It.IsAny<IHomeDbCache>()))
                .Callback((IConnection _, string _, SessionConfig _, Bookmarks _, IHomeDbCache _) => routingTable.Remove(uriA))
                .Throws(new SessionExpiredException("failed init"));

            discovery.Setup(
                    x => x.DiscoverAsync(connB, "", null, Bookmarks.Empty, It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(NewRoutingTable(new[] { uriA }, new[] { uriA }, new[] { uriA }));

            var manager = NewRoutingTableManager(routingTable, poolManagerMock.Object, discovery.Object);

            // When
            var newRoutingTable = await manager
                .UpdateRoutingTableAsync(routingTable, AccessMode.Read, "", null, Bookmarks.Empty);

            // Then
            newRoutingTable.All().Should().ContainInOrder(uriA);
            routingTable.All().Should().ContainInOrder(uriB);
        }

        [Fact]
        public async Task ShouldLogServiceUnavailable()
        {
            var error = new ServiceUnavailableException("Procedure not found");
            var uri = new Uri("neo4j://123:456");
            var routingTable = new RoutingTable(null, new List<Uri> { uri });
            var poolManagerMock = new Mock<IClusterConnectionPoolManager>();
            poolManagerMock.Setup(x => x.CreateClusterConnectionAsync(uri, It.IsAny<SessionConfig>()))
                .Returns(Task.FromResult(new Mock<IConnection>().Object));

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .Throws(error);

            var logger = new Mock<INeo4jLogger>();
            logger.Setup(x => x.Warn(It.IsAny<Exception>(), It.IsAny<string>(), It.IsAny<object[]>()));

            var manager = NewRoutingTableManager(
                routingTable,
                poolManagerMock.Object,
                discovery.Object,
                neo4JLogger: logger.Object);

            await manager.UpdateRoutingTableAsync(routingTable, AccessMode.Read, "", null, Bookmarks.Empty);

            logger.Verify(x => x.Warn(error, It.IsAny<string>(), It.IsAny<object[]>()));
        }

        [Fact]
        public async Task ShouldPropagateSecurityException()
        {
            var error = new AuthenticationException("Procedure not found");
            var uri = new Uri("neo4j://123:456");
            var routingTable = new RoutingTable(null, new List<Uri> { uri });
            var poolManagerMock = new Mock<IClusterConnectionPoolManager>();
            poolManagerMock.Setup(x => x.CreateClusterConnectionAsync(uri, It.IsAny<SessionConfig>()))
                .ReturnsAsync(new Mock<IConnection>().Object);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .Throws(error);

            var logger = new Mock<INeo4jLogger>();
            logger.Setup(x => x.Error(It.IsAny<Exception>(), It.IsAny<string>(), It.IsAny<object[]>()));

            var manager = NewRoutingTableManager(
                routingTable,
                poolManagerMock.Object,
                discovery.Object,
                neo4JLogger: logger.Object);

            var exc = await Record.ExceptionAsync(
                () =>
                    manager.UpdateRoutingTableAsync(routingTable, AccessMode.Read, "", null, Bookmarks.Empty));

            exc.Should().Be(error);
            logger.Verify(x => x.Error(error, It.IsAny<string>(), It.IsAny<object[]>()));
        }

        [Fact]
        public async Task ShouldPropagateInvalidBookmarkException()
        {
            var error = new InvalidBookmarkException("Invalid bookmark");
            var uri = new Uri("neo4j://123:456");
            var routingTable = new RoutingTable(null, new List<Uri> { uri });
            var poolManagerMock = new Mock<IClusterConnectionPoolManager>();
            poolManagerMock.Setup(x => x.CreateClusterConnectionAsync(uri, It.IsAny<SessionConfig>()))
                .ReturnsAsync(new Mock<IConnection>().Object);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "",
                        It.IsAny<SessionConfig>(),
                        It.IsAny<Bookmarks>(),
                        It.IsAny<IHomeDbCache>()))
                .Throws(error);

            var logger = new Mock<INeo4jLogger>();
            logger.Setup(x => x.Error(It.IsAny<Exception>(), It.IsAny<string>(), It.IsAny<object[]>()));

            var manager = NewRoutingTableManager(
                routingTable,
                poolManagerMock.Object,
                discovery.Object,
                neo4JLogger: logger.Object);

            var exc = await Record.ExceptionAsync(
                () =>
                    manager.UpdateRoutingTableAsync(
                        routingTable,
                        AccessMode.Read,
                        "",
                        SessionConfig.Default, Bookmarks.From("Invalid bookmarks")));

            exc.Should().Be(error);
            logger.Verify(x => x.Error(error, It.IsAny<string>(), It.IsAny<object[]>()));
        }

        [Fact]
        public async Task ShouldTryNextRouterIfNoReader()
        {
            // Given
            var uriA = new Uri("neo4j://123:1");
            var uriB = new Uri("neo4j://123:2");
            var connA = new Mock<IConnection>().Object;
            var connB = new Mock<IConnection>().Object;

            var uriX = new Uri("neo4j://456:1");
            var uriY = new Uri("neo4j://789:2");

            var routingTable = new RoutingTable(null, new List<Uri> { uriA, uriB });
            var poolManagerMock = new Mock<IClusterConnectionPoolManager>();
            poolManagerMock.SetupSequence(
                    x => x.CreateClusterConnectionAsync(
                        It.IsAny<Uri>(),
                        It.IsAny<SessionConfig>()))
                .ReturnsAsync(connA)
                .ReturnsAsync(connB);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .Callback(
                    (IConnection c, string _, SessionConfig _, Bookmarks _, IHomeDbCache _) =>
                        throw new NotSupportedException($"Unknown uri: {c.Server.Address}"));

            discovery.Setup(
                    x => x.DiscoverAsync(connA, "", null, Bookmarks.Empty, It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(NewRoutingTable(new[] { uriX }, new Uri[0], new[] { uriX }));

            discovery.Setup(
                    x => x.DiscoverAsync(connB, "", null, Bookmarks.Empty, It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(NewRoutingTable(new[] { uriY }, new[] { uriY }, new[] { uriY }));

            var manager = NewRoutingTableManager(routingTable, poolManagerMock.Object, discovery.Object);

            // When
            var updateRoutingTable = await manager.UpdateRoutingTableAsync(
                routingTable,
                AccessMode.Read,
                "",
                null,
                Bookmarks.Empty);

            // Then
            updateRoutingTable.All().Should().ContainInOrder(uriY);
            updateRoutingTable.IsReadingInAbsenceOfWriter(AccessMode.Read).Should().BeFalse();
        }

        [Fact]
        public async Task ShouldAcceptRoutingTableIfNoWriter()
        {
            // Given
            var uriA = new Uri("neo4j://123:1");
            var connA = new Mock<IConnection>().Object;
            var uriX = new Uri("neo4j://456:1");

            var routingTable = new RoutingTable(null, new List<Uri> { uriA });
            var poolManagerMock = new Mock<IClusterConnectionPoolManager>();
            poolManagerMock.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(connA);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .Callback(
                    (IConnection c, string _, SessionConfig _, Bookmarks _, IHomeDbCache _) =>
                        throw new NotSupportedException($"Unknown uri: {c.Server?.Address}"));

            discovery.Setup(
                    x => x.DiscoverAsync(connA, "", null, Bookmarks.Empty, It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(NewRoutingTable(new[] { uriX }, new[] { uriX }));

            var manager = NewRoutingTableManager(routingTable, poolManagerMock.Object, discovery.Object);

            // When
            var updateRoutingTable = await manager.UpdateRoutingTableAsync(
                routingTable,
                AccessMode.Read,
                "",
                null,
                Bookmarks.Empty);

            // Then
            updateRoutingTable.All().Should().ContainInOrder(uriX);
            updateRoutingTable.IsReadingInAbsenceOfWriter(AccessMode.Read).Should().BeTrue();
        }

        [Fact]
        public async Task ShouldTryNextRouterOnDiscoveryError()
        {
            // Given
            var uriA = new Uri("bolt://server1");
            var uriB = new Uri("bolt://server2");
            var uriC = new Uri("bolt://server3");
            var uriD = new Uri("bolt://server4");
            var uriE = new Uri("bolt://server5");

            var connE = Mock.Of<IConnection>();

            var routingTable = Mock.Of<IRoutingTable>();

            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager
                .Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>());

            poolManager
                .Setup(x => x.CreateClusterConnectionAsync(uriE, It.IsAny<SessionConfig>()))
                .ReturnsAsync(connE);

            var discovery = new Mock<IDiscovery>();
            discovery
                .Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .Throws(new ServiceUnavailableException("something went wrong"));

            discovery
                .Setup(x => x.DiscoverAsync(connE, "", null, Bookmarks.Empty, It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(routingTable);

            var logger = new Mock<INeo4jLogger>();
            logger.Setup(
                x => x.Warn(It.IsAny<ServiceUnavailableException>(), It.IsAny<string>(), It.IsAny<object[]>()));

            var existingRoutingTable = new RoutingTable(null, new[] { uriA, uriB, uriC, uriD, uriE });
            var manager = NewRoutingTableManager(
                existingRoutingTable,
                poolManager.Object,
                discovery.Object,
                neo4JLogger: logger.Object);

            // When
            var result = await manager
                .UpdateRoutingTableAsync(existingRoutingTable, AccessMode.Read, "", null, Bookmarks.Empty);

            // Then
            result.Should().Be(routingTable);
            discovery
                .Verify(
                    x => x.DiscoverAsync(
                        It.Is<IConnection>(c => c != connE),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()),
                    Times.Exactly(4));

            discovery.Verify(
                x => x.DiscoverAsync(connE, "", null, Bookmarks.Empty, It.IsAny<IHomeDbCache>()),
                Times.Once);

            logger.Verify(
                x =>
                    x.Warn(
                        It.IsAny<ServiceUnavailableException>(),
                        It.IsAny<string>(),
                        It.IsAny<object[]>()),
                Times.Exactly(4));
        }

        [Fact]
        public async Task ShouldTryNextRouterOnConnectionError()
        {
            // Given
            var uriA = new Uri("bolt://server1");
            var uriB = new Uri("bolt://server2");
            var uriC = new Uri("bolt://server3");
            var uriD = new Uri("bolt://server4");
            var uriE = new Uri("bolt://server5");

            var connE = Mock.Of<IConnection>();

            var routingTable = Mock.Of<IRoutingTable>();

            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .Throws(new Neo4jException("timed out"));

            poolManager.Setup(x => x.CreateClusterConnectionAsync(uriE, It.IsAny<SessionConfig>()))
                .ReturnsAsync(connE);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .Throws(new ServiceUnavailableException("something went wrong"));

            discovery.Setup(
                    x => x.DiscoverAsync(connE, "", null, Bookmarks.Empty, It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(routingTable);

            var logger = new Mock<INeo4jLogger>();
            logger.Setup(
                x =>
                    x.Warn(It.IsAny<ServiceUnavailableException>(), It.IsAny<string>(), It.IsAny<object[]>()));

            var existingRoutingTable = new RoutingTable(null, new[] { uriA, uriB, uriC, uriD, uriE });
            var manager =
                NewRoutingTableManager(
                    existingRoutingTable,
                    poolManager.Object,
                    discovery.Object,
                    neo4JLogger: logger.Object);

            // When
            var result =
                await manager.UpdateRoutingTableAsync(
                    existingRoutingTable,
                    AccessMode.Read,
                    "",
                    null,
                    Bookmarks.Empty);

            // Then
            result.Should().Be(routingTable);
            discovery
                .Verify(
                    x => x.DiscoverAsync(
                        It.Is<IConnection>(c => c != connE),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()),
                    Times.Never);

            discovery.Verify(
                x => x.DiscoverAsync(connE, "", null, Bookmarks.Empty, It.IsAny<IHomeDbCache>()),
                Times.Once);

            logger.Verify(
                x => x.Warn(
                    It.IsAny<Neo4jException>(),
                    It.IsAny<string>(),
                    It.IsAny<object[]>()),
                Times.Exactly(4));
        }
    }

    public class ForgetServer
    {
        [Fact]
        public void ShouldRemoveFromCorrectRoutingTable()
        {
            var defaultRoutingTable =
                new RoutingTable(null, new[] { server01 }, new[] { server02, server05 }, new[] { server03 }, 60);

            var fooRoutingTable =
                new RoutingTable("foo", new[] { server04, server05 }, new[] { server05 }, new[] { server06 }, 80);

            var barRoutingTable =
                new RoutingTable("bar", new[] { server07 }, new[] { server08 }, new[] { server09, server05 }, 100);

            var manager = new RoutingTableManager(
                Mock.Of<IInitialServerAddressProvider>(),
                Mock.Of<IDiscovery>(),
                Mock.Of<IClusterConnectionPoolManager>(),
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue,
                defaultRoutingTable,
                fooRoutingTable,
                barRoutingTable);

            manager.ForgetServer(server05, "foo");

            manager.RoutingTableFor("foo").Routers.Should().BeEquivalentTo(server04);
            manager.RoutingTableFor("foo").Readers.Should().BeEmpty();
            manager.RoutingTableFor("foo").Writers.Should().BeEquivalentTo(server06);

            manager.RoutingTableFor("").Routers.Should().BeEquivalentTo(server01);
            manager.RoutingTableFor("").Readers.Should().BeEquivalentTo(server02, server05);
            manager.RoutingTableFor("").Writers.Should().BeEquivalentTo(server03);

            manager.RoutingTableFor("bar").Routers.Should().BeEquivalentTo(server07);
            manager.RoutingTableFor("bar").Readers.Should().BeEquivalentTo(server08);
            manager.RoutingTableFor("bar").Writers.Should().BeEquivalentTo(server09, server05);
        }

        [Fact]
        public void ShouldRemoveFromEveryRoutingTable()
        {
            var defaultRoutingTable =
                new RoutingTable(null, new[] { server01 }, new[] { server02, server05 }, new[] { server03 }, 60);

            var fooRoutingTable =
                new RoutingTable("foo", new[] { server04, server05 }, new[] { server05 }, new[] { server06 }, 80);

            var barRoutingTable =
                new RoutingTable("bar", new[] { server07 }, new[] { server08 }, new[] { server09, server05 }, 100);

            var manager = new RoutingTableManager(
                Mock.Of<IInitialServerAddressProvider>(),
                Mock.Of<IDiscovery>(),
                Mock.Of<IClusterConnectionPoolManager>(),
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue,
                defaultRoutingTable,
                fooRoutingTable,
                barRoutingTable);

            manager.ForgetServer(server05);

            manager.RoutingTableFor("").All().Should().NotContain(server05);
            manager.RoutingTableFor("foo").All().Should().NotContain(server05);
            manager.RoutingTableFor("bar").All().Should().NotContain(server05);
        }

        [Fact]
        public void ShouldRemoveWriterFromCorrectRoutingTable()
        {
            var defaultRoutingTable =
                new RoutingTable(null, new[] { server01 }, new[] { server02, server05 }, new[] { server03 }, 60);

            var fooRoutingTable =
                new RoutingTable(
                    "foo",
                    new[] { server04, server06 },
                    new[] { server05 },
                    new[] { server06, server04 },
                    80);

            var barRoutingTable =
                new RoutingTable("bar", new[] { server07 }, new[] { server08 }, new[] { server09, server05 }, 100);

            var manager = new RoutingTableManager(
                Mock.Of<IInitialServerAddressProvider>(),
                Mock.Of<IDiscovery>(),
                Mock.Of<IClusterConnectionPoolManager>(),
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue,
                defaultRoutingTable,
                fooRoutingTable,
                barRoutingTable);

            manager.ForgetWriter(server06, "foo");

            manager.RoutingTableFor("foo").Routers.Should().BeEquivalentTo(server04, server06);
            manager.RoutingTableFor("foo").Readers.Should().BeEquivalentTo(server05);
            manager.RoutingTableFor("foo").Writers.Should().BeEquivalentTo(server04);

            manager.RoutingTableFor("").Routers.Should().BeEquivalentTo(server01);
            manager.RoutingTableFor("").Readers.Should().BeEquivalentTo(server02, server05);
            manager.RoutingTableFor("").Writers.Should().BeEquivalentTo(server03);

            manager.RoutingTableFor("bar").Routers.Should().BeEquivalentTo(server07);
            manager.RoutingTableFor("bar").Readers.Should().BeEquivalentTo(server08);
            manager.RoutingTableFor("bar").Writers.Should().BeEquivalentTo(server09, server05);
        }
    }

    public class MultiDatabase
    {
        [Theory]
        [InlineData(AccessMode.Read)]
        [InlineData(AccessMode.Write)]
        public async Task ShouldAllowMultipleRoutingTables(AccessMode mode)
        {
            var defaultRoutingTable =
                new RoutingTable(null, new[] { server01 }, new[] { server02 }, new[] { server03 }, 60);

            var fooRoutingTable =
                new RoutingTable("foo", new[] { server04 }, new[] { server05 }, new[] { server06 }, 80);

            var barRoutingTable =
                new RoutingTable("bar", new[] { server07 }, new[] { server08 }, new[] { server09 }, 100);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(defaultRoutingTable);

            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "foo",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(fooRoutingTable);

            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "bar",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(barRoutingTable);

            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>);

            var initialAddressProvider = new Mock<IInitialServerAddressProvider>();
            initialAddressProvider.Setup(x => x.Get()).Returns(new HashSet<Uri> { server01, server04, server07 });

            var manager = new RoutingTableManager(
                initialAddressProvider.Object,
                discovery.Object,
                poolManager.Object,
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue);

            // When
            var routingTable1 = await manager.EnsureRoutingTableForModeAsync(mode, null, false, null, Bookmarks.Empty);
            var routingTable2 =
                await manager.EnsureRoutingTableForModeAsync(mode, "foo", false, null, Bookmarks.Empty);

            var routingTable3 =
                await manager.EnsureRoutingTableForModeAsync(mode, "bar", false, null, Bookmarks.Empty);

            routingTable1.Should().Be(defaultRoutingTable);
            routingTable2.Should().Be(fooRoutingTable);
            routingTable3.Should().Be(barRoutingTable);

            manager.RoutingTableFor(null).Should().Be(defaultRoutingTable);
            manager.RoutingTableFor("").Should().Be(defaultRoutingTable);
            manager.RoutingTableFor("foo").Should().Be(fooRoutingTable);
            manager.RoutingTableFor("bar").Should().Be(barRoutingTable);
        }

        [Fact]
        public async Task ShouldRemoveStaleEntriesOnUpdate()
        {
            var fooRoutingTable =
                new RoutingTable("foo", new[] { server04 }, new[] { server05 }, new[] { server06 }, 1);

            var barRoutingTable =
                new RoutingTable("bar", new[] { server07 }, new[] { server08 }, new[] { server09 }, 4);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "foo",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(fooRoutingTable);

            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "bar",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(barRoutingTable);

            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>);

            var initialAddressProvider = new Mock<IInitialServerAddressProvider>();
            initialAddressProvider.Setup(x => x.Get()).Returns(new HashSet<Uri> { server01, server04, server07 });

            var manager = new RoutingTableManager(
                initialAddressProvider.Object,
                discovery.Object,
                poolManager.Object,
                Mock.Of<INeo4jLogger>(),
                TimeSpan.FromSeconds(1));

            // When
            var routingTable1 =
                await manager.EnsureRoutingTableForModeAsync(AccessMode.Read, "foo", false, null, Bookmarks.Empty);

            routingTable1.Should().Be(fooRoutingTable);

            await Task.Delay(2001);

            // An update should trigger an implicit clean-up of stale entries
            var routingTable2 =
                await manager.EnsureRoutingTableForModeAsync(AccessMode.Read, "bar", false, null, Bookmarks.Empty);

            routingTable2.Should().Be(barRoutingTable);

            manager.RoutingTableFor("foo").Should().BeNull();
            manager.RoutingTableFor("bar").Should().Be(barRoutingTable);
        }

        [Fact]
        public async Task ShouldIsolateEntriesFromFailures()
        {
            var defaultRoutingTable =
                new RoutingTable(null, new[] { server01 }, new[] { server02 }, new[] { server03 }, 60);

            var fooRoutingTable =
                new RoutingTable("foo", new[] { server04 }, new[] { server05 }, new[] { server06 }, 80);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(defaultRoutingTable);

            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "foo",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(fooRoutingTable);

            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "bar",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ThrowsAsync(new FatalDiscoveryException("message"));

            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>());

            var initialAddressProvider = new Mock<IInitialServerAddressProvider>();
            initialAddressProvider.Setup(x => x.Get()).Returns(new HashSet<Uri> { server01, server04, server07 });

            var manager = new RoutingTableManager(
                initialAddressProvider.Object,
                discovery.Object,
                poolManager.Object,
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue);

            // When
            var routingTable1 =
                await manager.EnsureRoutingTableForModeAsync(AccessMode.Write, null, false, null, Bookmarks.Empty);

            var routingTable2 =
                await manager.EnsureRoutingTableForModeAsync(AccessMode.Write, "foo", false, null, Bookmarks.Empty);

            routingTable1.Should().Be(defaultRoutingTable);
            routingTable2.Should().Be(fooRoutingTable);

            manager.Awaiting(
                    m => m.EnsureRoutingTableForModeAsync(AccessMode.Write, "bar", false, null, Bookmarks.Empty))
                .Should()
                .Throw<FatalDiscoveryException>();

            manager.RoutingTableFor("").Should().Be(defaultRoutingTable);
            manager.RoutingTableFor("foo").Should().Be(fooRoutingTable);
        }

        [Fact]
        public void ShouldThrowOnFatalDiscovery()
        {
            var error = new FatalDiscoveryException("message");

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "bar",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ThrowsAsync(error);

            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>());

            var initialAddressProvider = new Mock<IInitialServerAddressProvider>();
            initialAddressProvider.Setup(x => x.Get()).Returns(new HashSet<Uri> { server01, server04, server07 });

            var manager = new RoutingTableManager(
                initialAddressProvider.Object,
                discovery.Object,
                poolManager.Object,
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue);

            manager.Awaiting(
                    m => m.EnsureRoutingTableForModeAsync(AccessMode.Write, "bar", false, null, Bookmarks.Empty))
                .Should()
                .Throw<FatalDiscoveryException>()
                .Which.Should()
                .Be(error);
        }

        [Fact]
        public async Task ShouldReuseExistingRoutingTableWhenDatabaseCameFromHomeDbCache()
        {
            var cachedHomeDbTable =
                new RoutingTable("db_alice", new[] { server01 }, new[] { server02 }, new[] { server03 }, 1000);

            var discovery = new Mock<IDiscovery>();

            var manager = new RoutingTableManager(
                Mock.Of<IInitialServerAddressProvider>(),
                discovery.Object,
                Mock.Of<IClusterConnectionPoolManager>(),
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue,
                cachedHomeDbTable);

            var result = await manager.EnsureRoutingTableForModeAsync(
                AccessMode.Read,
                "db_alice",
                true,
                null,
                Bookmarks.Empty);

            result.Should().Be(cachedHomeDbTable);
            discovery.Verify(
                x => x.DiscoverAsync(
                    It.IsAny<IConnection>(),
                    It.IsAny<string>(),
                    It.IsAny<SessionConfig>(),
                    It.IsAny<Bookmarks>(),
                    It.IsAny<IHomeDbCache>()),
                Times.Never);
        }

        [Fact]
        public async Task ShouldRediscoverHomeDatabaseWhenCachedNameIsStale()
        {
            var staleTable = new Mock<IRoutingTable>();
            staleTable.Setup(x => x.Database).Returns("db_alice");
            staleTable.Setup(x => x.IsStale(It.IsAny<AccessMode>())).Returns(true);
            staleTable.Setup(x => x.Routers).Returns(new List<Uri> { server01 });

            var freshTable =
                new RoutingTable("db_bob", new[] { server04 }, new[] { server05 }, new[] { server06 }, 1000);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        It.IsAny<string>(),
                        It.IsAny<SessionConfig>(),
                        It.IsAny<Bookmarks>(),
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(freshTable);

            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>);

            var initialAddressProvider = new Mock<IInitialServerAddressProvider>();
            initialAddressProvider.Setup(x => x.Get()).Returns(new HashSet<Uri> { server01 });

            var manager = new RoutingTableManager(
                initialAddressProvider.Object,
                discovery.Object,
                poolManager.Object,
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue,
                staleTable.Object);

            await manager.EnsureRoutingTableForModeAsync(
                AccessMode.Read,
                "db_alice",
                true,
                null,
                Bookmarks.Empty);

            discovery.Verify(
                x => x.DiscoverAsync(
                    It.IsAny<IConnection>(),
                    "",
                    It.IsAny<SessionConfig>(),
                    It.IsAny<Bookmarks>(),
                    It.IsAny<IHomeDbCache>()),
                Times.Once);

            discovery.Verify(
                x => x.DiscoverAsync(
                    It.IsAny<IConnection>(),
                    "db_alice",
                    It.IsAny<SessionConfig>(),
                    It.IsAny<Bookmarks>(),
                    It.IsAny<IHomeDbCache>()),
                Times.Never);
        }

        [Fact]
        public async Task ShouldPassBookmarkDownToDiscovery()
        {
            var bookmark = Bookmarks.From("bookmark-1", "bookmark-2");
            var rt = new RoutingTable("foo", new[] { server01 }, new[] { server02 }, new[] { server03 }, 10);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "foo",
                        null,
                        bookmark,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(rt);

            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>());

            var initialAddressProvider = new Mock<IInitialServerAddressProvider>();
            initialAddressProvider.Setup(x => x.Get()).Returns(new HashSet<Uri> { server01 });

            var manager = new RoutingTableManager(
                initialAddressProvider.Object,
                discovery.Object,
                poolManager.Object,
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue);

            var routingTable =
                await manager.EnsureRoutingTableForModeAsync(AccessMode.Write, "foo", false, null, bookmark);

            routingTable.Should().Be(rt);
            discovery.Verify(
                x => x.DiscoverAsync(
                    It.IsAny<IConnection>(),
                    "foo",
                    null,
                    bookmark,
                    It.IsAny<IHomeDbCache>()),
                Times.Once);
        }
    }

    public class ConnectionPoolUpdate
    {
        [Fact]
        public async Task ShouldReportForgottenServerAsAddedWhenRediscovered()
        {
            var expiredRoutingTable =
                new RoutingTable("neo4j", new[] { server01 }, new[] { server01 }, new[] { server01 }, 0);

            var refreshedRoutingTable =
                new RoutingTable("neo4j", new[] { server01 }, new[] { server01 }, new[] { server01 }, 1000);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "neo4j",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(refreshedRoutingTable);

            List<Uri> addedServers = null;
            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>);

            poolManager.Setup(x => x.UpdateConnectionPoolAsync(It.IsAny<IEnumerable<Uri>>(), It.IsAny<IEnumerable<Uri>>()))
                .Callback<IEnumerable<Uri>, IEnumerable<Uri>>((added, _) => addedServers = added.ToList())
                .Returns(Task.CompletedTask);

            var manager = NewRoutingTableManager(expiredRoutingTable, poolManager.Object, discovery.Object);
            manager.ForgetServer(server01);

            await manager.EnsureRoutingTableForModeAsync(AccessMode.Write, "neo4j", false, null, Bookmarks.Empty);

            addedServers.Should().Contain(server01);
        }

        [Fact]
        public async Task ShouldNotReportServerAsRemovedWhileAnotherRoutingTableStillHasIt()
        {
            var expiredFooRoutingTable =
                new RoutingTable("foo", new[] { server04 }, new[] { server05 }, new[] { server06 }, 0);

            var barRoutingTable =
                new RoutingTable("bar", new[] { server07 }, new[] { server05 }, new[] { server09 }, 1000);

            var refreshedFooRoutingTable =
                new RoutingTable("foo", new[] { server04 }, new[] { server04 }, new[] { server04 }, 1000);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "foo",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(refreshedFooRoutingTable);

            List<Uri> removedServers = null;
            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>);

            poolManager.Setup(x => x.UpdateConnectionPoolAsync(It.IsAny<IEnumerable<Uri>>(), It.IsAny<IEnumerable<Uri>>()))
                .Callback<IEnumerable<Uri>, IEnumerable<Uri>>((_, removed) => removedServers = removed.ToList())
                .Returns(Task.CompletedTask);

            var manager = new RoutingTableManager(
                Mock.Of<IInitialServerAddressProvider>(),
                discovery.Object,
                poolManager.Object,
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue,
                expiredFooRoutingTable,
                barRoutingTable);

            await manager.EnsureRoutingTableForModeAsync(AccessMode.Write, "foo", false, null, Bookmarks.Empty);

            removedServers.Should().BeEquivalentTo(new[] { server06 });
        }

        [Fact]
        public async Task ShouldReportServersOnlyInPurgedRoutingTablesAsRemoved()
        {
            var expiredFooRoutingTable =
                new RoutingTable("foo", new[] { server04 }, new[] { server05 }, new[] { server06 }, 0);

            var agedBarRoutingTable =
                new RoutingTable("bar", new[] { server07 }, new[] { server05 }, new[] { server09 }, 0);

            var refreshedFooRoutingTable =
                new RoutingTable("foo", new[] { server04 }, new[] { server04 }, new[] { server04 }, 1000);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "foo",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(refreshedFooRoutingTable);

            List<Uri> removedServers = null;
            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>);

            poolManager.Setup(x => x.UpdateConnectionPoolAsync(It.IsAny<IEnumerable<Uri>>(), It.IsAny<IEnumerable<Uri>>()))
                .Callback<IEnumerable<Uri>, IEnumerable<Uri>>((_, removed) => removedServers = removed.ToList())
                .Returns(Task.CompletedTask);

            var manager = new RoutingTableManager(
                Mock.Of<IInitialServerAddressProvider>(),
                discovery.Object,
                poolManager.Object,
                Mock.Of<INeo4jLogger>(),
                TimeSpan.Zero,
                expiredFooRoutingTable,
                agedBarRoutingTable);

            await manager.EnsureRoutingTableForModeAsync(AccessMode.Write, "foo", false, null, Bookmarks.Empty);

            removedServers.Should().BeEquivalentTo(new[] { server05, server06, server07, server09 });
        }
    }

    public class ForceUpdateAsyncMethod
    {
        [Fact]
        public async Task ShouldReplaceCachedTableEvenWhenNotStale()
        {
            var cachedRoutingTable =
                new RoutingTable("foo", new[] { server04 }, new[] { server05 }, new[] { server06 }, 1000);

            var refreshedRoutingTable =
                new RoutingTable("foo", new[] { server07 }, new[] { server08 }, new[] { server09 }, 1000);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "foo",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(refreshedRoutingTable);

            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>);

            var initialAddressProvider = new Mock<IInitialServerAddressProvider>();
            initialAddressProvider.Setup(x => x.Get()).Returns(new HashSet<Uri> { server04 });

            var manager = new RoutingTableManager(
                initialAddressProvider.Object,
                discovery.Object,
                poolManager.Object,
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue,
                cachedRoutingTable);

            // the cached table is not stale, so a plain EnsureRoutingTableForModeAsync would return it as-is
            manager.RoutingTableFor("foo").Should().Be(cachedRoutingTable);

            var result = await manager.ForceUpdateAsync("foo", null, Bookmarks.Empty);

            result.Should().Be(refreshedRoutingTable);
            manager.RoutingTableFor("foo").Should().Be(refreshedRoutingTable);
        }

        [Fact]
        public async Task ShouldAcceptRoutingTableWithoutWriters()
        {
            // A forced update (testkit's ForcedRoutingTableUpdate / driver.update_routing_table())
            // has no write intent of its own - a router response with readers but no writers
            // should still be accepted, not treated as stale.
            var router = new Uri("bolt://server-01");
            var reader = new Uri("bolt://server-02");

            var refreshedRoutingTable =
                new RoutingTable("foo", new[] { router }, new[] { reader }, Enumerable.Empty<Uri>(), 1000);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "foo",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(refreshedRoutingTable);

            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .ReturnsAsync(Mock.Of<IConnection>);

            var initialAddressProvider = new Mock<IInitialServerAddressProvider>();
            initialAddressProvider.Setup(x => x.Get()).Returns(new HashSet<Uri> { router });

            var manager = new RoutingTableManager(
                initialAddressProvider.Object,
                discovery.Object,
                poolManager.Object,
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue);

            var result = await manager.ForceUpdateAsync("foo", null, Bookmarks.Empty);

            result.Should().Be(refreshedRoutingTable);
        }

        [Fact]
        public async Task ShouldRediscoverFromTheInitialRoutersNotTheDiscardedCachedOnes()
        {
            // Discarding the cached table is what sends rediscovery back to the initial routers.
            // Keeping the cached table and relying only on skipping the staleness check would
            // silently rediscover from the cached routers instead.
            var cachedRouter = new Uri("bolt://cached-router");
            var seedRouter = new Uri("bolt://seed-router");

            var cachedRoutingTable =
                new RoutingTable("foo", new[] { cachedRouter }, new[] { server05 }, new[] { server06 }, 1000);

            var refreshedRoutingTable =
                new RoutingTable("foo", new[] { server07 }, new[] { server08 }, new[] { server09 }, 1000);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(
                    x => x.DiscoverAsync(
                        It.IsAny<IConnection>(),
                        "foo",
                        null,
                        Bookmarks.Empty,
                        It.IsAny<IHomeDbCache>()))
                .ReturnsAsync(refreshedRoutingTable);

            var contactedRouters = new List<Uri>();
            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(It.IsAny<Uri>(), It.IsAny<SessionConfig>()))
                .Callback<Uri, SessionConfig>((uri, _) => contactedRouters.Add(uri))
                .ReturnsAsync(Mock.Of<IConnection>);

            var initialAddressProvider = new Mock<IInitialServerAddressProvider>();
            initialAddressProvider.Setup(x => x.Get()).Returns(new HashSet<Uri> { seedRouter });

            var manager = new RoutingTableManager(
                initialAddressProvider.Object,
                discovery.Object,
                poolManager.Object,
                Mock.Of<INeo4jLogger>(),
                TimeSpan.MaxValue,
                cachedRoutingTable);

            await manager.ForceUpdateAsync("foo", null, Bookmarks.Empty);

            contactedRouters.Should().Contain(seedRouter);
            contactedRouters.Should().NotContain(cachedRouter);
        }
    }

    public class RoutingErrorPropagation
    {
        // We pass an empty address provider so the routing manager doesn't fall back to
        // the initial router list and retry. Without this, exceptions get collected twice
        // (once per attempt), which makes the counts harder to assert on.
        private static IInitialServerAddressProvider EmptyAddressProvider() =>
            Mock.Of<IInitialServerAddressProvider>(p => p.Get() == new HashSet<Uri>());

        [Fact]
        public async Task ShouldAttachPerRouterExceptionsAsAggregateInnerOnAllRoutersFailed()
        {
            // Two routers in the routing table, both of which refuse the connection.
            var uri1 = new Uri("bolt://router-1:7687");
            var uri2 = new Uri("bolt://router-2:7687");
            var error1 = new ServiceUnavailableException("Connection refused to router-1");
            var error2 = new ServiceUnavailableException("Connection refused to router-2");

            var routingTable = new RoutingTable(null, new[] { uri1, uri2 });
            var poolManager = new Mock<IClusterConnectionPoolManager>();

            // Both routers fail at the connection level - this is the bit that used to get swallowed
            poolManager.Setup(x => x.CreateClusterConnectionAsync(uri1, It.IsAny<SessionConfig>()))
                .ThrowsAsync(error1);
            poolManager.Setup(x => x.CreateClusterConnectionAsync(uri2, It.IsAny<SessionConfig>()))
                .ThrowsAsync(error2);

            var manager = NewRoutingTableManager(routingTable, poolManager.Object, addressProvider: EmptyAddressProvider());

            var exception = await Record.ExceptionAsync(
                () => manager.UpdateRoutingTableAsync(AccessMode.Read, "", null, Bookmarks.Empty));

            // The top-level exception is still the same, no change to user surface
            exception.Should().BeOfType<ServiceUnavailableException>()
                .Which.Message.Should().Contain("Failed to connect to any routing server");

            // In this spike, the InnerException is an AggregateException
            // containing all the actual per-router causes. Before this spike, InnerException was null
            // and the connection refused errors were lost
            var aggregate = exception.InnerException.Should().BeOfType<AggregateException>().Subject;
            aggregate.InnerExceptions.Should().HaveCount(2)
                .And.Contain(error1)
                .And.Contain(error2);
        }

        [Fact]
        public async Task ShouldAttachDiscoveryExceptionInAggregate()
        {
            // This time the connection to the router succeeds, but the routing table discovery
            // query itself fails (e.g. times out, or the server returns a bad response).
            // This kind of exception was being logged and dropped, so you'd have to look
            // in the logs to know what actually went wrong
            var uri = new Uri("bolt://router:7687");
            var discoveryError = new ServiceUnavailableException("Timed out during routing discovery");
            var conn = Mock.Of<IConnection>();

            var routingTable = new RoutingTable(null, new[] { uri });
            var poolManager = new Mock<IClusterConnectionPoolManager>();
            poolManager.Setup(x => x.CreateClusterConnectionAsync(uri, It.IsAny<SessionConfig>()))
                .ReturnsAsync(conn);

            var discovery = new Mock<IDiscovery>();
            discovery.Setup(x => x.DiscoverAsync(conn, It.IsAny<string>(), It.IsAny<SessionConfig>(),
                    It.IsAny<Bookmarks>(), It.IsAny<IHomeDbCache>()))
                .ThrowsAsync(discoveryError);

            var manager = NewRoutingTableManager(routingTable, poolManager.Object, discovery.Object,
                addressProvider: EmptyAddressProvider());

            var exception = await Record.ExceptionAsync(
                () => manager.UpdateRoutingTableAsync(AccessMode.Read, "", null, Bookmarks.Empty));

            // Same top-level exception as before.
            exception.Should().BeOfType<ServiceUnavailableException>()
                .Which.Message.Should().Contain("Failed to connect to any routing server");

            // And the discovery error is now preserved as the inner cause
            var aggregate = exception.InnerException.Should().BeOfType<AggregateException>().Subject;
            aggregate.InnerExceptions.Should().ContainSingle().Which.Should().Be(discoveryError);
        }
    }
}
